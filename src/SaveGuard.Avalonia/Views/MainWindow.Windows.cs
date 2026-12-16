using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using SaveGuard.Core.Models;
using SaveGuard.Core.Abstractions;
using SaveGuard.Platform.Windows;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class MainWindow
{
    private IDesktopShell? _shell;
    private WindowPlacement? _placement;
    private bool _exit;
    private GameProfile? _lastRunning;

    private void InitializeDesktop()
    {
        RestoreBounds();
        Opened += OnFirstOpen;
        PositionChanged += (_, _) => CaptureBounds();
        SizeChanged += (_, _) => CaptureBounds();
        PropertyChanged += (_, e) =>
        {
            if (e.Property != WindowStateProperty) return;
            if (WindowState == WindowState.Minimized && CanHide)
                Dispatcher.UIThread.Post(() =>
                {
                    if (!_closed && CanHide && WindowState == WindowState.Minimized) HideToTray();
                });
            else if (_placement != null && WindowState != WindowState.Minimized)
                _placement = _placement with { Maximized = WindowState == WindowState.Maximized };
        };
        Closing += OnClosingWindow;
    }

    private bool LegacyConflict => OperatingSystem.IsWindows() && !_legacyCheck.IsEnabled;

    private bool CanHide => !_exit && _legacyCheck.IsEnabled && _session.Settings.MinimizeToTray && _shell?.Visible == true;

    private void OnFirstOpen(object? sender, EventArgs e)
    {
        Opened -= OnFirstOpen;
        if (OperatingSystem.IsWindows()) _legacyCheck.Start();
        _session.Watch();
        CaptureBounds();
        if (!OperatingSystem.IsWindows() || TryGetPlatformHandle() is not { } native) return;
        _shell = new WindowsShell(native.Handle);
        Win32Properties.AddWndProcHookCallback(this, ProcessMessage);
        _shell.Open += () => Dispatcher.UIThread.Post(ShowFromTray);
        _shell.Quick += () => Dispatcher.UIThread.Post(QuickFromWindows);
        _shell.Exit += () => Dispatcher.UIThread.Post(ExitFromTray);
        _shell.TrayLost += () => Dispatcher.UIThread.Post(ShowFromTray);
        LocalizeTray();
        var key = _session.Settings.QuickBackupHotkey;
        if (!RegisterShortcut(key)) Status.Text = string.Format(Get("HotkeyUnavailable"), key);
        else if (!_shell.Visible) Status.Text = Get("TrayUnavailable");
        else if (_session.Settings.StartInTray) Dispatcher.UIThread.Post(HideToTray);
        if (_session.Settings.CheckUpdatesOnStartup) CheckAtStartup();
    }

    private nint ProcessMessage(nint hwnd, uint message, nint wParam, nint lParam, ref bool handled)
    {
        if (OperatingSystem.IsWindows() && _shell is WindowsShell shell && shell.Handle(message, wParam, lParam)) handled = true;
        return 0;
    }

    private void LocalizeTray()
    {
        if (_shell == null) return;
        _shell.OpenText = Get("TrayOpen");
        _shell.QuickText = Get("QuickBackup");
        _shell.ExitText = Get("TrayExit");
    }

    private bool RegisterShortcut(string? value)
    {
        if (!OperatingSystem.IsWindows() || _shell == null) return false;
        return WindowsShortcut.TryParse(value, token =>
        {
            if (!Enum.TryParse<Key>(token, true, out var k) || !Enum.IsDefined(k)) return 0;
            return (uint)Avalonia.Win32.Input.KeyInterop.VirtualKeyFromKey(k);
        }, out var shortcut) && _shell.Register(shortcut.Modifiers, shortcut.Key);
    }

    private async void QuickFromWindows()
    {
        if (_closed || _busy || !Workspace.IsEnabled || OwnedWindows.Count != 0) return;
        var game = _session.Running ?? Selected;
        if (game == null) { ReportError(Get("NoGameForQuickBackup")); return; }
        await AddBackup(true, game);
    }

    private void ExitFromTray()
    {
        if (_closed) return;
        if (_busy || OwnedWindows.Count != 0) { ShowFromTray(); return; }
        _exit = true;
        Close();
    }

    private void ShowFromTray()
    {
        if (_closed) return;
        var maximized = _placement?.Maximized == true;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized)
            WindowState = maximized ? WindowState.Maximized : WindowState.Normal;
        Activate();
        OwnedWindows.LastOrDefault()?.Activate();
    }

    private void HideToTray()
    {
        if (_closed || LegacyConflict || _shell?.Visible != true || OwnedWindows.Count != 0) return;
        Hide();
        if (!_busy) SaveBounds();
    }

    private void OnClosingWindow(object? sender, WindowClosingEventArgs e)
    {
        if (e.CloseReason == WindowCloseReason.WindowClosing && !_exit)
        {
            if (_busy) { e.Cancel = true; return; }
            if (CanHide)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
        }
        if (!_busy) SaveBounds();
    }

    private void RestoreBounds()
    {
        if (_session.Settings.MainWindow is not { } saved ||
            !double.IsFinite(saved.Left) || !double.IsFinite(saved.Top) ||
            !double.IsFinite(saved.Width) || !double.IsFinite(saved.Height) ||
            saved.Width <= 0 || saved.Height <= 0) return;
        var desired = new Rect(saved.Left, saved.Top, saved.Width, saved.Height);
        var screen = Screens.All.OrderByDescending(s =>
        {
            var overlap = desired.Intersect(s.WorkingArea.ToRect(s.Scaling));
            return overlap.Width * overlap.Height;
        }).FirstOrDefault();
        if (screen == null) return;
        var area = screen.WorkingArea.ToRect(screen.Scaling);
        Width = Math.Max(MinWidth, Math.Min(saved.Width, area.Width));
        Height = Math.Max(MinHeight, Math.Min(saved.Height, area.Height));
        var left = Math.Clamp(saved.Left, area.X, Math.Max(area.X, area.Right - Width));
        var top = Math.Clamp(saved.Top, area.Y, Math.Max(area.Y, area.Bottom - Height));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = PixelPoint.FromPoint(new Point(left, top), screen.Scaling);
        _placement = new(left, top, Width, Height, saved.Maximized);
        if (saved.Maximized) WindowState = WindowState.Maximized;
    }

    private void CaptureBounds()
    {
        if (_closed || !IsVisible || WindowState != WindowState.Normal ||
            Bounds.Width < MinWidth || Bounds.Height < MinHeight || Position.X <= -32000 || Position.Y <= -32000) return;
        _placement = new(Position.X / RenderScaling, Position.Y / RenderScaling,
            Bounds.Width, Bounds.Height, false);
    }

    private void SaveBounds()
    {
        CaptureBounds();
        if (_placement == null || _placement == _session.Settings.MainWindow || LegacyConflict) return;
        try { _session.SavePlacement(_placement); }
        catch (Exception ex) { ReportError(ex.Message); }
    }

    private void ReportError(string message)
    {
        if (_closed) return;
        Status.Text = message;
        if (_session.Settings.NotifyErrors) Notify(Get("Error"), message);
    }

    private void Notify(string title, string body)
    {
        if (!_closed && _session.Settings.NotificationsEnabled) _shell?.Notify(title, body);
    }

    private void RunningChanged(GameProfile? current)
    {
        if (_closed) return;
        UpdateGame();
        if (OperatingSystem.IsLinux())
            Status.Text = current == null ? Get("Ready") : string.Format(Get("GameStartedStatus"), current.Name);
        var game = current ?? _lastRunning;
        _lastRunning = current;
        if (!IsActive && game != null && _session.Settings.NotifyGameLifecycle)
            Notify("SaveGuard", string.Format(Get(current == null ? "GameStoppedStatus" : "GameStartedStatus"), game.Name));
    }
}
