using Microsoft.Extensions.DependencyInjection;
using SaveGuard.Core.Abstractions;
using SaveGuard.Platform.Windows.Archiving;
using SaveGuard.Platform.Windows.Processes;

using SaveGuard.Platform.Windows.Startup;
using SaveGuard.Platform.Windows.Steam;
using System.Runtime.Versioning;

[assembly: SupportedOSPlatform("windows")]

namespace SaveGuard.Platform.Windows;

public static class WindowsServices
{
    public static IServiceCollection AddWindowsServices(this IServiceCollection services)
    {
        services.AddSingleton<ISteamLibraryScanner, SteamLibraryScanner>();
        services.AddSingleton<IExecutableFinder, ExecutableFinder>();
        services.AddSingleton<ISaveFolderScanner, SaveFolderScanner>();
        services.AddSingleton<IGameLauncher, GameLauncher>();
        services.AddSingleton<IProcessWatcher, ProcessWatcher>();
        services.AddSingleton<IStartupService, StartupService>();
        return services;
    }
}
