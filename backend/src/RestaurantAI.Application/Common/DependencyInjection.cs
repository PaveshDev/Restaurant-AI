using Microsoft.Extensions.DependencyInjection;
using RestaurantAI.Application.Features.AiAssistant;
using RestaurantAI.Application.Features.Authentication;
using RestaurantAI.Application.Features.Customers;
using RestaurantAI.Application.Features.Menu;
using RestaurantAI.Application.Features.Restaurants;
using RestaurantAI.Application.Features.Rewards;
using RestaurantAI.Application.Features.Tables;

namespace RestaurantAI.Application.Common;

/// <summary>
/// Registers Application layer services, validators, and feature handlers.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRestaurantService, RestaurantService>();
        services.AddScoped<ITenantAdminService, TenantAdminService>();

        services.AddScoped<ITableService, TableService>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IWelcomeRewardService, WelcomeRewardService>();
        services.AddScoped<IPublicScanService, PublicScanService>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<IAiSettingsService, AiSettingsService>();
        services.AddScoped<IRestaurantKnowledgeService, RestaurantKnowledgeService>();

        return services;
    }
}
