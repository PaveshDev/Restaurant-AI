using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Interfaces;

namespace RestaurantAI.Infrastructure.AI;

/// <summary>
/// Typed HTTP client communicating with the Python FastAPI/LangGraph AI service.
/// Enforces shared-secret header auth, short timeouts, and bounded retries without logging PII or secrets.
/// </summary>
public sealed class AiAssistantHttpClient : IAiAssistantClient
{
    private const int MaxAttempts = 2;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly ILogger<AiAssistantHttpClient> _logger;

    public AiAssistantHttpClient(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<AiAssistantHttpClient> logger)
    {
        _httpClient = httpClient;
        _apiKey = configuration["AI_SERVICE_API_KEY"]
                  ?? configuration["AiService:ApiKey"]
                  ?? string.Empty;
        _logger = logger;
    }

    public async Task<AiAssistantChatResponse> SendMenuChatAsync(
        AiAssistantChatRequest request,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/v1/menu-chat")
                {
                    Content = JsonContent.Create(request, options: JsonOptions)
                };

                if (!string.IsNullOrWhiteSpace(_apiKey))
                {
                    httpRequest.Headers.Add("X-Api-Key", _apiKey);
                }

                using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    var payload = await response.Content.ReadFromJsonAsync<AiServiceWireResponse>(JsonOptions, cancellationToken);
                    if (payload is null)
                    {
                        return Failure("invalid_response");
                    }

                    return new AiAssistantChatResponse(
                        payload.Reply ?? string.Empty,
                        payload.ReferencedItemIds ?? [],
                        payload.NeedsServerConfirmation,
                        string.IsNullOrWhiteSpace(payload.ModelName) ? "gemini" : payload.ModelName,
                        payload.InputTokens,
                        payload.OutputTokens,
                        payload.LatencyMs,
                        Success: true);
                }

                var status = (int)response.StatusCode;
                if (status >= 500 && attempt < MaxAttempts)
                {
                    continue;
                }

                _logger.LogWarning("AI service returned HTTP {StatusCode} for TenantId={TenantId}", status, request.TenantId);
                return Failure($"http_{status}");
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt < MaxAttempts)
                    continue;

                _logger.LogWarning("AI service request timed out for TenantId={TenantId}", request.TenantId);
                return Failure("timeout");
            }
            catch (HttpRequestException)
            {
                if (attempt < MaxAttempts)
                    continue;

                _logger.LogWarning("AI service connection failed for TenantId={TenantId}", request.TenantId);
                return Failure("network_error");
            }
        }

        return Failure("ai_unavailable");
    }

    private static AiAssistantChatResponse Failure(string errorCategory) =>
        new(string.Empty, [], true, "unknown", 0, 0, 0, false, errorCategory);

    private sealed record AiServiceWireResponse(
        string? Reply,
        IReadOnlyList<Guid>? ReferencedItemIds,
        bool NeedsServerConfirmation,
        string? ModelName,
        int InputTokens,
        int OutputTokens,
        int LatencyMs);
}
