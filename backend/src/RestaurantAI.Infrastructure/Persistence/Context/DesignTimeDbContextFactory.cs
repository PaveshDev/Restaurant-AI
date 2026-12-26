using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using RestaurantAI.Infrastructure.Identity;

namespace RestaurantAI.Infrastructure.Persistence.Context;

/// <summary>
/// Design-time factory for EF Core migration tooling without requiring live database credentials.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationManager();
        config.AddUserSecrets("RestaurantAI-API-Local");
        ProjectEnvironment.Load(config, Directory.GetCurrentDirectory());
        var connectionString = config["DATABASE_URL"] ?? "Host=localhost;Database=restaurantai_design;Username=postgres";

        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName));

        return new ApplicationDbContext(optionsBuilder.Options, new TenantContext());
    }
}
