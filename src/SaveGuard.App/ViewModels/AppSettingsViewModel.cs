using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// ViewModel окна настроек приложения.
/// </summary>
public sealed partial class AppSettingsViewModel : ObservableObject
{
    private readonly IStartupService _startupService;
    private readonly ILogger<AppSettingsViewModel> _logger;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _watchModeEnabled;

    [ObservableProperty]
    private bool _minimizeToTray = true;

    [ObservableProperty]
    private string _quickBackupHotkey = string.Empty;

    /// <summary>Результат диалога: сохранил ли пользователь изменения.</summary>
    public bool? DialogResult { get; private set; }

    /// <summary>Событие закрытия окна.</summary>
    public event EventHandler<bool>? CloseRequested;

    public AppSettingsViewModel(
        AppSettings settings,
        IStartupService startupService,
        ILogger<AppSettingsViewModel> logger)
    {
        _startupService = startupService;
        _logger = logger;

        _watchModeEnabled = settings.WatchModeEnabled;
        _minimizeToTray = settings.MinimizeToTray;
        _quickBackupHotkey = settings.QuickBackupHotkey ?? string.Empty;

        // Текущее состояние автозапуска берём из реестра (источник истины).
        _startWithWindows = _startupService.IsEnabled;
    }

    [RelayCommand]
    private void Save()
    {
        Close(true);
    }

    [RelayCommand]
    private void Cancel() => Close(false);

    private void Close(bool result)
    {
        DialogResult = result;
        CloseRequested?.Invoke(this, result);
    }
}
