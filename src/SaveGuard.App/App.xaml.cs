using SaveGuard.Platform.Windows;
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
    private Infrastructure.Config.DataDirectoryLease? _lease;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _lease = new Infrastructure.Config.DataDirectoryLease(new Infrastructure.Config.AppPaths(), true);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "SaveGuard", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }
        _host = BuildHost();

        // Создаём папки данных приложения и настраиваем логирование.
        _host.Services.GetRequiredService<IAppPaths>().EnsureCreated();
        _host.Start();

        var logger = _host.Services.GetRequiredService<ILogger<App>>();
        var version = typeof(App).Assembly.GetName().Version?.ToString() ?? "0.0.0";
        logger.LogInformation("SaveGuard запущен. Версия {Version}", version);

        // Задаём локализацию для XAML-привязок и применяем язык интерфейса.
        Services.Localization.Instance.SetService(_host.Services.GetRequiredService<ILocalizationService>());
        var startupSettings = _host.Services.GetRequiredService<IConfigStore>().Load();
        var appPaths = _host.Services.GetRequiredService<IAppPaths>();
        if (!appPaths.SetBackupsFolder(startupSettings.BackupRootFolder))
        {
            startupSettings.BackupRootFolder = appPaths.BackupsFolder;
            _host.Services.GetRequiredService<IConfigStore>().Save(startupSettings);
        }
        else
        {
            startupSettings.BackupRootFolder = appPaths.BackupsFolder;
        }
        try
        {
            _host.Services.GetRequiredService<Services.ILanguageService>().Apply(startupSettings.Language);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось применить язык интерфейса");
        }

        // Применяем тему оформления из настроек.
        try
        {
            _host.Services.GetRequiredService<Services.IThemeService>().Apply(startupSettings.Theme);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось применить тему оформления");
        }

        // Глобальные обработчики необработанных исключений.
        DispatcherUnhandledException += (_, args) =>
        {
            logger.LogError(args.Exception, "Необработанное исключение в UI-потоке");
            var localization = _host?.Services.GetService<ILocalizationService>();
            MessageBox.Show(
                localization is null
                    ? $"Произошла непредвиденная ошибка:\n{args.Exception.Message}"
                    : localization.Format("UnexpectedError", args.Exception.Message),
                "SaveGuard",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        if (startupSettings.StartInTray)
        {
            mainWindow.StartHiddenInTray();
        }
        else
        {
            mainWindow.Show();
        }

        // Тихая проверка обновлений при запуске (если включена в настройках).
        _ = mainWindow.RunStartupUpdateCheckAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.StopAsync().GetAwaiter().GetResult();
        _host?.Dispose();
        Log.CloseAndFlush();
        _lease?.Dispose();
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
        builder.Services.AddInfrastructure().AddWindowsServices();
        builder.Services.AddApp();

        return builder.Build();
    }
}
