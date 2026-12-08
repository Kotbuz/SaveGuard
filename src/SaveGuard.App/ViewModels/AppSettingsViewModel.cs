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
    private readonly INotificationService _notifications;
    private readonly IUpdateService _updateService;
    private readonly ILogger<AppSettingsViewModel> _logger;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _watchModeEnabled;

    [ObservableProperty]
    private bool _minimizeToTray = true;

    [ObservableProperty]
    private bool _notificationsEnabled = true;

    [ObservableProperty]
    private bool _notifyAutoBackup = true;

    [ObservableProperty]
    private bool _notifyQuickBackup = true;

    [ObservableProperty]
    private bool _notifyErrors = true;

    [ObservableProperty]
    private bool _notifyRestore = true;

    [ObservableProperty]
    private bool _notifyGameLifecycle = true;

    [ObservableProperty]
    private string _quickBackupHotkey = string.Empty;

    /// <summary>Проверять обновления при запуске.</summary>
    [ObservableProperty]
    private bool _checkUpdatesOnStartup;

    /// <summary>Тема оформления: "System", "Light" или "Dark".</summary>
    [ObservableProperty]
    private string _theme = "System";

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
        INotificationService notifications,
        IUpdateService updateService,
        ILogger<AppSettingsViewModel> logger)
    {
        _startupService = startupService;
        _notifications = notifications;
        _updateService = updateService;
        _logger = logger;

        _watchModeEnabled = settings.WatchModeEnabled;
        _minimizeToTray = settings.MinimizeToTray;
        _notificationsEnabled = settings.NotificationsEnabled;
        _notifyAutoBackup = settings.NotifyAutoBackup;
        _notifyQuickBackup = settings.NotifyQuickBackup;
        _notifyErrors = settings.NotifyErrors;
        _notifyRestore = settings.NotifyRestore;
        _notifyGameLifecycle = settings.NotifyGameLifecycle;
        _quickBackupHotkey = settings.QuickBackupHotkey ?? string.Empty;
        _checkUpdatesOnStartup = settings.CheckUpdatesOnStartup;
        _theme = settings.Theme;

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

    /// <summary>Показать тестовое системное уведомление.</summary>
    [RelayCommand]
    private void TestNotification() => _notifications.ShowTest();

    /// <summary>Текущая версия приложения (для отображения).</summary>
    public string AppVersion => _updateService.CurrentVersion;

    /// <summary>Проверить обновления и, при подтверждении, установить.</summary>
    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        var update = await _updateService.CheckForUpdatesAsync();
        if (update is null)
        {
            System.Windows.MessageBox.Show(
                $"У вас последняя версия ({_updateService.CurrentVersion}).",
                "SaveGuard", System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Доступна новая версия {update.Version} (у вас {_updateService.CurrentVersion}).\n\n" +
            "Скачать и установить сейчас? Приложение перезапустится.",
            "SaveGuard", System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (confirm == System.Windows.MessageBoxResult.Yes)
        {
            await _updateService.DownloadAndApplyAsync();
        }
    }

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
