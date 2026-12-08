using Microsoft.Extensions.DependencyInjection;
using SaveGuard.Core.Abstractions;
using SaveGuard.Infrastructure.Config;

namespace SaveGuard.Infrastructure;

/// <summary>
/// Регистрация сервисов слоя Infrastructure в DI-контейнере.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Добавляет реализации инфраструктурного слоя (пути, хранилище конфигурации).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAppPaths, AppPaths>();
        services.AddSingleton<IConfigStore, JsonConfigStore>();
        return services;
    }
}
