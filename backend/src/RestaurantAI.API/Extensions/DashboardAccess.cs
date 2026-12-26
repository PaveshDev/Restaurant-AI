using System.Net;
using Hangfire.Dashboard;

namespace RestaurantAI.API.Extensions;

public sealed class DashboardAccess(bool development) : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        if (http.User.Identity?.IsAuthenticated != true || !http.User.IsInRole("SuperAdmin")) return false;
        return !development || (http.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip));
    }
}
