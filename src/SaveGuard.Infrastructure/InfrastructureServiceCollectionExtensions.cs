using Microsoft.Extensions.DependencyInjection;
using SaveGuard.Core.Abstractions;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using SaveGuard.Infrastructure.Localization;
using SaveGuard.Infrastructure.Processes;

namespace SaveGuard.Infrastructure;

/// <summary>
/// Регистрация сервисов слоя Infrastructure в DI-контейнере.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Общие службы конфигурации, архивирования и планирования.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAppPaths, AppPaths>();
        services.AddSingleton<IConfigStore, JsonConfigStore>();
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<IBackupHistoryService, BackupHistoryService>();
        services.AddSingleton<IBackupArchiveInspector, BackupArchiveInspector>();
        services.AddSingleton<IBackupTransferService, BackupTransferService>();
        services.AddSingleton<IRestoreService, RestoreService>();
        services.AddSingleton<IBackupScheduler, BackupScheduler>();
        return services;
    }
}
