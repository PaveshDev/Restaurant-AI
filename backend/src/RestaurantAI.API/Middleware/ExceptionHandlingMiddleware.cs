using System.Net;
using System.Text.Json;
using RestaurantAI.Domain.Exceptions;

namespace RestaurantAI.API.Middleware;

/// <summary>
/// Translates domain and tenant access exceptions into structured RFC-7807 problem responses.
/// </summary>
public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            await WriteProblemAsync(context, HttpStatusCode.Conflict, "Conflict", "Data changed. Refresh and try again.");
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            await WriteProblemAsync(context, HttpStatusCode.Conflict, "Conflict", "This record already exists.");
        }
        catch (TenantAccessException ex)
        {
            _logger.LogWarning(ex, "Tenant boundary violation");
            await WriteProblemAsync(context, HttpStatusCode.Forbidden, "Tenant Access Denied", ex.Message);
        }
        catch (NotFoundException ex)
        {
            await WriteProblemAsync(context, HttpStatusCode.NotFound, "Not Found", ex.Message);
        }
        catch (ConflictException ex)
        {
            await WriteProblemAsync(context, HttpStatusCode.Conflict, "Conflict", ex.Message);
        }
        catch (DomainException ex)
        {
            await WriteProblemAsync(context, HttpStatusCode.BadRequest, "Validation Error", ex.Message);
        }
        catch (Exception ex) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError("Request {TraceId} failed in {Endpoint} with {ErrorType}", context.TraceIdentifier,
                context.GetEndpoint()?.DisplayName, ex.GetType().Name);
            await WriteProblemAsync(context, HttpStatusCode.InternalServerError, "Request failed",
                "Reference " + context.TraceIdentifier);
        }
    }

    private static async Task WriteProblemAsync(
        HttpContext context,
        HttpStatusCode statusCode,
        string title,
        string detail)
    {
        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/problem+json";

        var payload = JsonSerializer.Serialize(new
        {
            status = (int)statusCode,
            title,
            detail
        });

        await context.Response.WriteAsync(payload);
    }
}
