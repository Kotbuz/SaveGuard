using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SaveGuard.App.ViewModels;
using SaveGuard.App.Views;
using SaveGuard.Core.Abstractions;
using SaveGuard.Infrastructure;
using Serilog;

namespace SaveGuard.App;

/// <summary>
/// Точка входа приложения. Настраивает DI-хост, логирование и запускает главное окно.
/// </summary>
public partial class App : Application
{
    private IHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = BuildHost();

        // Создаём папки данных приложения и настраиваем логирование.
        _host.Services.GetRequiredService<IAppPaths>().EnsureCreated();
        _host.Start();

        var logger = _host.Services.GetRequiredService<ILogger<App>>();
        var version = typeof(App).Assembly.GetName().Version?.ToString() ?? "0.0.0";
        logger.LogInformation("SaveGuard запущен. Версия {Version}", version);

        // Глобальные обработчики необработанных исключений.
        DispatcherUnhandledException += (_, args) =>
        {
            logger.LogError(args.Exception, "Необработанное исключение в UI-потоке");
            MessageBox.Show(
                $"Произошла непредвиденная ошибка:\n{args.Exception.Message}",
                "SaveGuard",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.StopAsync().GetAwaiter().GetResult();
        _host?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static IHost BuildHost()
    {
        var builder = Host.CreateApplicationBuilder();

        // Логирование через Serilog в файл %AppData%\SaveGuard\logs.
        var appPaths = new Infrastructure.Config.AppPaths();
        appPaths.EnsureCreated();

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                System.IO.Path.Combine(appPaths.LogsFolder, "saveguard-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(Log.Logger, dispose: true);

        // Регистрация слоёв приложения.
        builder.Services.AddInfrastructure();
        builder.Services.AddApp();

        return builder.Build();
    }
}
