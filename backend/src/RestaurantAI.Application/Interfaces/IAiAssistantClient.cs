using RestaurantAI.Application.Features.AiAssistant;

namespace RestaurantAI.Application.Interfaces;

/// <summary>
/// HTTP client abstraction over the Python Gemini/LangGraph AI menu assistant service.
/// </summary>
public interface IAiAssistantClient
{
    Task<AiAssistantChatResponse> SendMenuChatAsync(
        AiAssistantChatRequest request,
        CancellationToken cancellationToken = default);
}
