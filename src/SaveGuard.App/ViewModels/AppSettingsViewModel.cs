using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveGuard.App.Services;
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

    /// <summary>Идёт ли сейчас ожидание нажатия клавиши.</summary>
    [ObservableProperty]
    private bool _isCapturingHotkey;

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

    /// <summary>Текст на кнопке выбора горячей клавиши.</summary>
    public string HotkeyButtonText => IsCapturingHotkey
        ? "Нажмите клавишу…"
        : string.IsNullOrWhiteSpace(QuickBackupHotkey)
            ? "Назначить клавишу"
            : QuickBackupHotkey;

    /// <summary>Начать ожидание нажатия клавиши.</summary>
    [RelayCommand]
    private void CaptureHotkey()
    {
        IsCapturingHotkey = true;
    }

    /// <summary>Сбросить горячую клавишу (отключить).</summary>
    [RelayCommand]
    private void ResetHotkey()
    {
        IsCapturingHotkey = false;
        QuickBackupHotkey = string.Empty;
    }

    /// <summary>
    /// Применить захваченную комбинацию (вызывается из code-behind окна).
    /// </summary>
    public void ApplyCapturedHotkey(uint modifiers, uint key)
    {
        QuickBackupHotkey = HotkeyService.Format(modifiers, key);
        IsCapturingHotkey = false;
    }

    /// <summary>Отменить ожидание (например, по Escape).</summary>
    public void CancelCapture() => IsCapturingHotkey = false;

    partial void OnQuickBackupHotkeyChanged(string value) =>
        OnPropertyChanged(nameof(HotkeyButtonText));

    partial void OnIsCapturingHotkeyChanged(bool value) =>
        OnPropertyChanged(nameof(HotkeyButtonText));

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
