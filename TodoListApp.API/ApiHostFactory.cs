using FluentValidation;
using Microsoft.AspNetCore.HttpOverrides;
using PainvenNotificator;
using System.Threading.RateLimiting;
using TodoListApp.API.Model;

namespace TodoListApp.API;

/// <summary>Общая сборка HTTP API для отдельного процесса и локального WPF-хоста.</summary>
public static class ApiHostFactory
{
    public static WebApplication Create(string[] args, Action<WebApplicationBuilder>? configureBuilder = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.AddEnvironmentVariables();
        configureBuilder?.Invoke(builder);

        builder.Services.AddTelegramNotificationsWithGeodata(builder.Configuration, options =>
        {
            options.AppPrefix = "Todo";
        });

        builder.Services.AddValidatorsFromAssembly(typeof(ApiHostFactory).Assembly, includeInternalTypes: true);
        builder.Services.AddMemoryCache();
        builder.Services.ConfigureMyDatabaseRepositories(builder.Configuration);
        builder.Services.Configure<ApiKeyConfiguration>(builder.Configuration.GetSection(nameof(ApiKeyConfiguration)));
        builder.Services.AddScoped<AuthApiKeyMiddleware>();
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiHostFactory).Assembly);
        builder.Services.AddAuthorization();
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: "global",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(3),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));
            options.RejectionStatusCode = 429;
        });

        var app = builder.Build();
        if (!builder.Configuration.GetValue<bool>("Hosting:LocalMode"))
            app.UseHttpsRedirection();

        app.UseRateLimiter();
        app.UseMiddleware<AuthApiKeyMiddleware>();
        app.UseAuthorization();
        app.MapControllers();

        if (!builder.Configuration.GetValue<bool>("Hosting:LocalMode"))
        {
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                _ = Task.Run(async () =>
                {
                    var notificator = app.Services.GetRequiredService<IApiEventNotificator>();
                    await notificator.Notify("API запущен");
                });
            });
        }

        return app;
    }
}