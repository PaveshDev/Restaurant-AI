using Microsoft.Extensions.Configuration;
using Npgsql;

namespace RestaurantAI.Infrastructure.Persistence.Context;

public static class ProjectEnvironment
{
    public static void Load(ConfigurationManager config, string startDirectory)
    {
        var root = new DirectoryInfo(startDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "backend", "RestaurantAI.sln")))
            root = root.Parent;

        var path = root == null ? null : Path.Combine(root.FullName, ".env");
        if (File.Exists(path))
        {
            try
            {
                foreach (var (key, value) in DotNetEnv.Env.NoEnvVars().Load(path))
                {
                    if (string.IsNullOrWhiteSpace(value) || key.StartsWith("GEMINI_")) continue;
                    var name = key switch
                    {
                        "JWT_ISSUER" => "Jwt:Issuer",
                        "JWT_AUDIENCE" => "Jwt:Audience",
                        _ => key.Replace("__", ":")
                    };
                    config[name] = value;
                }
            }
            catch (Exception)
            {
                throw new InvalidOperationException("Cannot read the project .env. Check its quoting and permissions.");
            }
        }

        config.AddEnvironmentVariables();
        if (string.IsNullOrWhiteSpace(config["DATABASE_URL"]) && config["POSTGRES_PASSWORD"] is { Length: > 0 } password)
        {
            config["DATABASE_URL"] = new NpgsqlConnectionStringBuilder
            {
                Host = "localhost",
                Port = config.GetValue("POSTGRES_PORT", 55432),
                Database = config["POSTGRES_DB"] ?? "restaurantai",
                Username = config["POSTGRES_USER"] ?? "restaurantai",
                Password = password
            }.ConnectionString;
        }
    }
}
