using TodoListApp.API.DataAccess;
using TodoListApp.API.DataAccess.Sqlite;
using TodoListApp.API.Services;
using TodoListApp.Core;
using TodoListApp.Core.Repositories.Interfaces;
using TodoListApp.Core.Repositories.Postgres.Base;
using TodoListApp.Core.Repositories.Postgres.Repositories;

namespace TodoListApp.API;


public static class DependencyInjectionHelper
{
    public static IServiceCollection ConfigureMyDatabaseRepositories(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? "PostgreSQL";

        if (provider.Equals("SQLite", StringComparison.OrdinalIgnoreCase))
        {
            var databasePath = configuration["Database:SqlitePath"];
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                databasePath = Path.Combine(appData, "TodoListApp", "todolist.db");
            }

            services.AddSingleton<IDapperDatabaseAccess>(_ => new SqliteDapperDatabaseAccess(databasePath));
            services.AddTransient<IAppLogger, SqliteAppLogger>();
            services.AddTransient<IUserRepository, PostgresBCryptUserValidator>();
            services.AddScoped<IJobItemRepository, SqliteJobItemRepository>()
                .Decorate<IJobItemRepository, CachedJobItemRepository>();
            services.AddScoped<IEmployeerRepository, SqliteEmployeerRepository>()
                .Decorate<IEmployeerRepository, CachedEmployeerRepository>();
        }
        else if (provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase) ||
                 provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("default")
                ?? throw new InvalidOperationException("ConnectionStrings:default is required for PostgreSQL.");

            services.AddTransient<IDapperDatabaseAccess>(_ => new PostgresDapperDatabaseAccess(connectionString));
            services.AddTransient<IAppLogger, PostgresAppLogger>();
            services.AddTransient<IUserRepository, PostgresBCryptUserValidator>();
            services.AddScoped<IJobItemRepository, PostgresJobItemRepository>()
                .Decorate<IJobItemRepository, CachedJobItemRepository>();
            services.AddScoped<IEmployeerRepository, PostgresEmployeerRepository>()
                .Decorate<IEmployeerRepository, CachedEmployeerRepository>();
        }
        else
        {
            throw new InvalidOperationException($"Unsupported database provider '{provider}'. Use SQLite or PostgreSQL.");
        }

        services.AddSingleton<IUserDataEncryptValidator, BCryptUserDataValidator>();
        services.AddHostedService<LogRetentionService>();
        return services;
    }
}