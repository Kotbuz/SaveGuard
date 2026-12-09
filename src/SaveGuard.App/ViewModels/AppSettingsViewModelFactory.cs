using Microsoft.Extensions.Logging;
using SaveGuard.App.Services;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// Создаёт экземпляры <see cref="AppSettingsViewModel"/>.
/// </summary>
public interface IAppSettingsViewModelFactory
{
    /// <summary>Создаёт ViewModel настроек приложения.</summary>
    AppSettingsViewModel Create(AppSettings settings);
}

/// <summary>
/// Реализация фабрики настроек приложения.
/// </summary>
public sealed class AppSettingsViewModelFactory : IAppSettingsViewModelFactory
{
    private readonly IStartupService _startupService;
    private readonly INotificationService _notifications;
    private readonly IUpdateService _updateService;
    private readonly IDialogService _dialogs;
    private readonly IAppPaths _appPaths;
    private readonly ILocalizationService _localization;
    private readonly ILogger<AppSettingsViewModel> _logger;

    public AppSettingsViewModelFactory(
        IStartupService startupService,
        INotificationService notifications,
        IUpdateService updateService,
        IDialogService dialogs,
        IAppPaths appPaths,
        ILocalizationService localization,
        ILogger<AppSettingsViewModel> logger)
    {
        _startupService = startupService;
        _notifications = notifications;
        _updateService = updateService;
        _dialogs = dialogs;
        _appPaths = appPaths;
        _localization = localization;
        _logger = logger;
    }

    public AppSettingsViewModel Create(AppSettings settings) =>
        new(settings, _startupService, _notifications, _updateService, _dialogs, _appPaths, _localization, _logger);
}
