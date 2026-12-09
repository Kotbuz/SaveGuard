using Microsoft.Extensions.DependencyInjection;
using SaveGuard.Core.Abstractions;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using SaveGuard.Infrastructure.Localization;
using SaveGuard.Infrastructure.Processes;
using SaveGuard.Infrastructure.Startup;
using SaveGuard.Infrastructure.Steam;

namespace SaveGuard.Infrastructure;

/// <summary>
/// Регистрация сервисов слоя Infrastructure в DI-контейнере.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Добавляет реализации инфраструктурного слоя (пути, хранилище конфигурации,
    /// сканер Steam, поиск исполняемых файлов, движок бэкапов, запуск игр, планировщик).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAppPaths, AppPaths>();
        services.AddSingleton<IConfigStore, JsonConfigStore>();
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<ISteamLibraryScanner, SteamLibraryScanner>();
        services.AddSingleton<IExecutableFinder, ExecutableFinder>();
        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<IBackupHistoryService, BackupHistoryService>();
        services.AddSingleton<IBackupArchiveInspector, BackupArchiveInspector>();
        services.AddSingleton<IBackupTransferService, BackupTransferService>();
        services.AddSingleton<ISaveFolderScanner, SaveFolderScanner>();
        services.AddSingleton<IRestoreService, RestoreService>();
        services.AddSingleton<IGameLauncher, GameLauncher>();
        services.AddSingleton<IBackupScheduler, BackupScheduler>();
        services.AddSingleton<IProcessWatcher, ProcessWatcher>();
        services.AddSingleton<IStartupService, StartupService>();
        return services;
    }
}
