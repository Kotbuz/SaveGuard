using System.ComponentModel;
using System.Windows;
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
    private readonly HotkeyService _hotkeyService;
    private bool _allowClose;

    public MainWindow(MainViewModel viewModel, ITrayService trayService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _trayService = trayService;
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
            _viewModel.StatusText = $"Горячая клавиша \"{hotkey}\" недоступна";
        }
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

    private void ExitApplication()
    {
        _allowClose = true;
        _hotkeyService.Dispose();
        _trayService.Dispose();
        Application.Current.Shutdown();
    }
}
