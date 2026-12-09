using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using SaveGuard.Core.Abstractions;
using SaveGuard.App.Services;
using SaveGuard.App.ViewModels;

namespace SaveGuard.App.Views;

/// <summary>
/// Главное окно приложения. Управляет треем, горячей клавишей и сворачиванием.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly ITrayService _trayService;
    private readonly ILocalizationService _loc;
    private readonly HotkeyService _hotkeyService;
    private bool _allowClose;

    public MainWindow(
        MainViewModel viewModel,
        ITrayService trayService,
        ILocalizationService localization)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _trayService = trayService;
        _loc = localization;
        DataContext = viewModel;

        _trayService.OpenRequested += (_, _) => RestoreFromTray();
        _trayService.QuickBackupRequested += async (_, _) => await _viewModel.QuickBackupFromTrayAsync();
        _trayService.ExitRequested += (_, _) => ExitApplication();

        _hotkeyService = new HotkeyService(this);
        _hotkeyService.QuickBackupPressed += async (_, _) => await _viewModel.QuickBackupFromTrayAsync();

        _viewModel.SettingsApplied += (_, _) => ApplyHotkey();

        Loaded += OnLoaded;
        Closing += OnClosing;
        StateChanged += OnStateChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _trayService.Show();
        ApplyHotkey();
    }

    private void ApplyHotkey()
    {
        var hotkey = _viewModel.QuickBackupHotkey;
        var ok = _hotkeyService.Register(hotkey);

        if (!string.IsNullOrWhiteSpace(hotkey) && !ok)
        {
            _viewModel.StatusText = _loc.Format("HotkeyUnavailable", hotkey);
        }
    }

    private void ToggleBackupActions(object sender, RoutedEventArgs e)
    {
        BackupActionsPopup.IsOpen = !BackupActionsPopup.IsOpen;
    }

    private void CloseBackupActions(object sender, RoutedEventArgs e)
    {
        BackupActionsPopup.IsOpen = false;
    }

    private void CloseBackupActionsOnWindowClick(object sender, MouseButtonEventArgs e)
    {
        if (BackupActionsPopup.IsOpen && !BackupActionsButton.IsMouseOver)
        {
            BackupActionsPopup.IsOpen = false;
        }
    }

    private void CloseBackupActionsOnPopupBackground(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, sender))
        {
            BackupActionsPopup.IsOpen = false;
        }
    }

    private void CloseBackupActionsOnDeactivated(object? sender, EventArgs e)
    {
        BackupActionsPopup.IsOpen = false;
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        // Свёртывание в трей при минимизации.
        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray)
        {
            Hide();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        // Если включено сворачивание в трей — прячем окно вместо закрытия.
        if (!_allowClose && _viewModel.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Тихая проверка обновлений при запуске (после показа окна).</summary>
    public Task RunStartupUpdateCheckAsync() => _viewModel.CheckUpdatesOnStartupAsync();

    /// <summary>Показывает значок в трее без открытия главного окна.</summary>
    public void StartHiddenInTray()
    {
        _trayService.Show();
        Show();
        Hide();
    }

    private void ExitApplication()
    {
        _allowClose = true;
        _hotkeyService.Dispose();
        _trayService.Dispose();
        Application.Current.Shutdown();
    }
}
