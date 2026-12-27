using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Markup;
using TodoListApp.ApiClient;
using TodoListApp.Desktop.Infrastructure;
using TodoListApp.Desktop.ViewModels.Windows;

namespace TodoListApp.Desktop;

public partial class App : Application
{
    public static IHost AppHost { get; private set; } = null!;

    public App()
    {
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

        DispatcherUnhandledException += (s, e) =>
        {
            e.Handled = true;
            UiErrors.Show(e.Exception, "Непредвиденная ошибка");
        };

        var assembly = GetType().Assembly;
        Directory.SetCurrentDirectory(Path.GetDirectoryName(assembly.Location) ?? AppContext.BaseDirectory);
        AppHost = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((context, config) =>
                config.AddUserSecrets(assembly, optional: true))
            .UseDefaultServiceProvider((context, options) =>
            {
                options.ValidateScopes = true;
                options.ValidateOnBuild = true;
            })
            .ConfigureServices((context, services) =>
            {
                services.AddSingleton<LocalApiEndpoint>();
                services.AddHostedService<InProcessApiHostedService>();

                services.AddTransient<RetryGetHandler>();
                services.AddHttpClient(nameof(TodoListAppApiClient), (sp, client) =>
                {
                    var endpoint = sp.GetRequiredService<LocalApiEndpoint>();
                    client.BaseAddress = endpoint.BaseAddress
                        ?? throw new InvalidOperationException("Встроенный API ещё не запущен.");
                    client.DefaultRequestHeaders.Add("X-API-KEY", endpoint.ApiKey);
                    client.Timeout = TimeSpan.FromSeconds(20);
                })
                .ConfigurePrimaryHttpMessageHandler(() =>
                    new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
                .AddHttpMessageHandler<RetryGetHandler>();

                services.AddSingleton<TodoListAppApiClient>(sp =>
                {
                    var factory = sp.GetRequiredService<IHttpClientFactory>();
                    return new TodoListAppApiClient(factory.CreateClient(nameof(TodoListAppApiClient)));
                });

                services.ConfigureMyOptions();
                services.ConfigureFactoryInitializators();
                services.ConfigureMyViewModels();
            })
            .Build();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            await AppHost.StartAsync();
            AppHost.Services.GetRequiredService<ThemeService>().ApplySaved();
            ShowMainWindow();
        }
        catch (Exception ex)
        {
            UiErrors.Show(ex, "Не удалось запустить приложение");
            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        try
        {
            // Do not synchronously block the WPF Dispatcher: hosted services may
            // need to resume on it while Kestrel is shutting down.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await AppHost.StopAsync(timeout.Token);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Ошибка остановки Host: {ex}");
        }

        try
        {
            if (AppHost is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync();
            else
                AppHost.Dispose();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Ошибка освобождения Host: {ex}");
        }

        base.OnExit(e);
    }

    private void ShowMainWindow()
    {
        var mainWindow = new MainWindow
        {
            Left = SystemParameters.PrimaryScreenWidth / 4,
            Top = SystemParameters.PrimaryScreenHeight / 4,
            Width = SystemParameters.PrimaryScreenWidth * 0.75d,
            Height = SystemParameters.PrimaryScreenHeight * 0.75d,
            DataContext = AppHost.Services.GetRequiredService<MainWindowViewModel>()
        };

        mainWindow.ShowDialog();
    }
}