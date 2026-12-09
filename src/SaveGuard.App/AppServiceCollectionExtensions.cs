using Microsoft.Extensions.DependencyInjection;
using SaveGuard.App.Services;
using SaveGuard.App.ViewModels;
using SaveGuard.App.Views;

namespace SaveGuard.App;

/// <summary>
/// Регистрация сервисов и представлений слоя приложения (WPF).
/// </summary>
public static class AppServiceCollectionExtensions
{
    /// <summary>
    /// Добавляет ViewModel-и, сервисы и окна приложения в DI-контейнер.
    /// </summary>
    public static IServiceCollection AddApp(this IServiceCollection services)
    {
        // Сервисы приложения.
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<ITrayService, TrayService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<IUpdateService, UpdateService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<ILanguageService, LanguageService>();

        // ViewModel-и и фабрики.
        services.AddSingleton<IGameEditorViewModelFactory, GameEditorViewModelFactory>();
        services.AddSingleton<IAppSettingsViewModelFactory, AppSettingsViewModelFactory>();
        services.AddSingleton<MainViewModel>();

        // Окна.
        services.AddSingleton<MainWindow>();
        services.AddTransient<GameEditorWindow>();
        services.AddTransient<BackupDetailsWindow>();

        return services;
    }
}
