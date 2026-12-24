using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Hosting;
using System.Net;
using System.Security.Cryptography;
using TodoListApp.API;

namespace TodoListApp.Desktop.Infrastructure;

/// <summary>Публикует динамический localhost URL и API key после запуска встроенного API.</summary>
public sealed class LocalApiEndpoint
{
    public Uri? BaseAddress { get; internal set; }
    public string ApiKey { get; internal set; } = string.Empty;
}

/// <summary>Запускает ASP.NET Core API в том же процессе, что и WPF-клиент.</summary>
public sealed class InProcessApiHostedService(LocalApiEndpoint endpoint) : IHostedService
{
    private WebApplication? api;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var databasePath = Path.Combine(appData, "TodoListApp", "todolist.db");
        var apiKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        api = ApiHostFactory.Create(Array.Empty<string>(), builder =>
        {
            builder.Configuration["Hosting:LocalMode"] = "true";
            builder.Configuration["Database:Provider"] = "SQLite";
            builder.Configuration["Database:SqlitePath"] = databasePath;
            builder.Configuration["ApiKeyConfiguration:ApiKey"] = apiKey;
            builder.WebHost.ConfigureKestrel(options =>
                options.Listen(IPAddress.Loopback, 0));
        });

        await api.StartAsync(cancellationToken);

        var server = api.Services.GetRequiredService<IServer>();
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses;
        var address = addresses?.FirstOrDefault(x => x.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Не удалось определить локальный адрес встроенного API.");

        endpoint.BaseAddress = new Uri(address.EndsWith('/') ? address : address + "/");
        endpoint.ApiKey = apiKey;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (api is null)
            return;

        try
        {
            await api.StopAsync(cancellationToken);
        }
        finally
        {
            await api.DisposeAsync();
            api = null;
            endpoint.BaseAddress = null;
            endpoint.ApiKey = string.Empty;
        }
    }
}