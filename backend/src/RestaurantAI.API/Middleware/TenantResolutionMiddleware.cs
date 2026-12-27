using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using RestaurantAI.Infrastructure.Persistence.Context;
using RestaurantAI.Application.Interfaces;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.API.Middleware;

/// <summary>
/// Resolves the active tenant context per request.
/// Authenticated requests derive tenant authority strictly from verified JWT claims;
/// anonymous public QR scan routes resolve tenant server-side solely from the QR token.
/// Client headers, query parameters, and request bodies are never trusted for tenant identity.
/// </summary>
public sealed class TenantResolutionMiddleware
{
    private const string PublicScanPrefix = "/api/public/scan/";
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ITenantContext tenantContext,
        IQrTenantResolver qrTenantResolver, ApplicationDbContext db)
    {
        var isSuperAdmin = context.User.IsInRole(nameof(UserRole.SuperAdmin));

        var tenantClaim = context.User.FindFirst("tenant_id")?.Value;
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var user = Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive) : null;
            if (user == null || !context.User.IsInRole(user.LoginRole().ToString()) || user.TenantId?.ToString() != tenantClaim ||
                (!isSuperAdmin && !await db.Tenants.AnyAsync(t => t.Id == user.TenantId &&
                    (t.Status == TenantStatus.Trial || t.Status == TenantStatus.Active))))
            {
                context.Response.StatusCode = 403;
                return;
            }
            if (user.LoginRole() == UserRole.RestaurantStaff)
                db.WaiterArea = user.ServiceArea;
        }
        if (Guid.TryParse(tenantClaim, out var claimTenantId))
        {
            tenantContext.SetTenant(claimTenantId, isSuperAdmin: isSuperAdmin);
        }
        else if (isSuperAdmin)
        {
            tenantContext.SetTenant(Guid.Empty, isSuperAdmin: true);
        }
        else if (!(context.User.Identity?.IsAuthenticated ?? false))
        {
            var qrToken = ExtractQrToken(context);
            if (!string.IsNullOrWhiteSpace(qrToken))
            {
                var resolved = await qrTenantResolver.ResolveByTokenAsync(qrToken, context.RequestAborted);
                if (resolved is not null)
                {
                    tenantContext.SetTenant(resolved.TenantId, resolved.RestaurantId);
                }
            }
        }

        await _next(context);
    }

    private static string? ExtractQrToken(HttpContext context)
    {
        if (context.Request.RouteValues.TryGetValue("qrToken", out var routeToken) &&
            routeToken is string tokenStr &&
            !string.IsNullOrWhiteSpace(tokenStr))
        {
            return Uri.UnescapeDataString(tokenStr);
        }

        var path = context.Request.Path.Value;
        if (string.IsNullOrEmpty(path) ||
            !path.StartsWith(PublicScanPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var remainder = path[PublicScanPrefix.Length..];
        var slashIndex = remainder.IndexOf('/');
        var segment = slashIndex >= 0 ? remainder[..slashIndex] : remainder;
        return string.IsNullOrWhiteSpace(segment) ? null : Uri.UnescapeDataString(segment);
    }
}
