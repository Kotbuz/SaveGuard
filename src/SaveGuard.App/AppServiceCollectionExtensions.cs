using Microsoft.Extensions.DependencyInjection;
using SaveGuard.App.ViewModels;
using SaveGuard.App.Views;

namespace SaveGuard.App;

/// <summary>
/// Регистрация сервисов и представлений слоя приложения (WPF).
/// </summary>
public static class AppServiceCollectionExtensions
{
    /// <summary>
    /// Добавляет ViewModel-и и окна приложения в DI-контейнер.
    /// </summary>
    public static IServiceCollection AddApp(this IServiceCollection services)
    {
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
