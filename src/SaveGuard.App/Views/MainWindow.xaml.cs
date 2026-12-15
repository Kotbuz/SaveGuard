using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using SaveGuard.Core.Models;
using Screen = System.Windows.Forms.Screen;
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
    private bool _maximized;
    private readonly DispatcherTimer _placementTimer = new() { Interval = TimeSpan.FromMilliseconds(750) };

    public MainWindow(
        MainViewModel viewModel,
        ITrayService trayService,
        ILocalizationService localization,
        IDialogService dialogs)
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

        RestorePlacement();
        ContentRendered += WhenRendered;
        void WhenRendered(object? sender, EventArgs e)
        {
            ContentRendered -= WhenRendered;
            Dispatcher.InvokeAsync(dialogs.PrepareGameEditor, DispatcherPriority.ApplicationIdle);
        }

        _placementTimer.Tick += (_, _) => SavePlacement();
        LocationChanged += SchedulePlacementSave;
        SizeChanged += SchedulePlacementSave;
        Loaded += OnLoaded;
        Closing += OnClosing;
        StateChanged += OnStateChanged;
    }

    private void RestorePlacement()
    {
        if (_viewModel.MainWindowPlacement is not { } saved ||
            !double.IsFinite(saved.Left) || !double.IsFinite(saved.Top) ||
            !double.IsFinite(saved.Width) || !double.IsFinite(saved.Height) ||
            saved.Width <= 0 || saved.Height <= 0) return;

        // Screen uses device pixels. WPF window coordinates use device-independent units.
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        var desired = new Rect(saved.Left, saved.Top, saved.Width, saved.Height);
        var area = Screen.AllScreens.Select(screen =>
        {
            var bounds = screen.WorkingArea;
            return new Rect(bounds.Left / dpi.DpiScaleX, bounds.Top / dpi.DpiScaleY,
                bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
        }).OrderByDescending(work =>
        {
            var overlap = Rect.Intersect(desired, work);
            return overlap.IsEmpty ? 0 : overlap.Width * overlap.Height;
        }).First();

        Width = Math.Max(MinWidth, Math.Min(saved.Width, area.Width));
        Height = Math.Max(MinHeight, Math.Min(saved.Height, area.Height));
        if (desired.IntersectsWith(area))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Math.Clamp(saved.Left, area.Left, Math.Max(area.Left, area.Right - Width));
            Top = Math.Clamp(saved.Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
        }

        _maximized = saved.Maximized;
        if (_maximized) WindowState = WindowState.Maximized;
    }

    private void SchedulePlacementSave(object? sender, EventArgs e)
    {
        if (!IsLoaded || WindowState == WindowState.Minimized) return;
        _placementTimer.Stop();
        _placementTimer.Start();
    }

    private void SavePlacement()
    {
        _placementTimer.Stop();
        var bounds = RestoreBounds;
        if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return;
        _viewModel.SaveWindowPlacement(new WindowPlacement(
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, _maximized));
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

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState != WindowState.Minimized)
        {
            _maximized = WindowState == WindowState.Maximized;
            SchedulePlacementSave(sender, e);
        }

        // Свёртывание в трей при минимизации.
        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray)
        {
            Hide();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        SavePlacement();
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
        WindowState = _maximized ? WindowState.Maximized : WindowState.Normal;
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
