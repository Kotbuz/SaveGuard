using SaveGuard.Core;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Services;
using SaveGuard.Infrastructure.Config;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly DesktopSession _session;
    private readonly DispatcherTimer _legacyCheck = new() { Interval = TimeSpan.FromSeconds(2) };
    private GameProfile? Selected => Games.SelectedItem as GameProfile;
    private BackupRow? Backup => History.SelectedItem as BackupRow;
    private CancellationTokenSource? _historyRequest;
    private GameEditorWindow? _preparedEditor;
    private bool _editorOpened;
    private bool _checkingLegacy;
    private bool _changingGames;
    private bool _busy;
    private bool _closed;

    public MainWindow() : this(new AppPaths()) { }

    public MainWindow(AppPaths paths)
    {
        InitializeComponent();
        _session = new DesktopSession(paths);
        try
        {
            Tabs.SelectionChanged += (_, _) =>
            {
                if (Tabs.SelectedItem == SettingsTab) EnsureSettingsPanel();
            };
            KeyDown += OnWindowKey;
            ActualThemeVariantChanged += (_, _) => UpdateThemeIcon();
            _session.RunningChanged += () =>
            {
                var game = _session.Running;
                Dispatcher.UIThread.Post(() => RunningChanged(game));
            };
            _session.Created += entry => Dispatcher.UIThread.Post(() =>
            {
                if (_closed) return;
                Status.Text = Get("BackupCreated") + " · " + Path.GetFileName(entry.ArchivePath);
                if (!IsActive && _session.Settings.NotifyAutoBackup)
                {
                    var game = _session.Settings.Games.FirstOrDefault(g => g.Id == entry.GameProfileId);
                    Notify(Get("AutoBackupNotifyTitle"), $"{game?.Name} · {BackupRow.Format(entry.SizeBytes)}");
                }
                if (Selected?.Id == entry.GameProfileId) RefreshHistory();
            });
            _session.Error += message => Dispatcher.UIThread.Post(() => ReportError(message));
            _legacyCheck.Tick += CheckLegacy;
            InitializeDesktop();
            Opened += (_, _) => Dispatcher.UIThread.Post(PrepareEditor, DispatcherPriority.ApplicationIdle);
            if (OperatingSystem.IsWindows() && _session.Settings.StartInTray) ShowActivated = false;
            Closed += (_, _) =>
            {
                _closed = true;
                _historyRequest?.Cancel();
                _preparedEditor?.Close();
                _legacyCheck.Stop();
                _shell?.Dispose();
                _session.Dispose();
            };
            ApplyAppearance();
            SetGames(null);
        }
        catch
        {
            _session.Dispose();
            throw;
        }
    }

    private AppSettingsPanel? _settingsPanel;
    private ThemeVariant? _themeOverride;
    private bool? _localeOverride;

    private AppSettingsPanel EnsureSettingsPanel()
    {
        if (_settingsPanel != null) return _settingsPanel;
        var panel = new AppSettingsPanel();
        panel.LoadSettings(_session.Settings);
        if (_themeOverride != null) panel.SetTheme(_themeOverride);
        if (_localeOverride is { } english) panel.SetLocale(english);
        panel.Applied += ApplySettings;
        panel.ExportRequested += Export;
        panel.ImportRequested += Import;
        panel.TestRequested += () =>
        {
            if (_shell?.Notify(Get("TestNotificationTitle"), Get("TestNotificationMessage")) != true)
                Status.Text = Get("TrayUnavailable");
        };
        panel.CheckRequested += CheckUpdates;
        _settingsPanel = panel;
        SettingsTab.Content = panel;
        return panel;
    }

    private async void CheckLegacy(object? sender, EventArgs e)
    {
        if (_closed || _checkingLegacy) return;
        _checkingLegacy = true;
        try { await Task.Run(_session.Verify); }
        catch (Exception ex)
        {
            if (_closed) return;
            _legacyCheck.Stop();
            Workspace.IsEnabled = false;
            Status.Text = ex.Message;
            ToolTip.SetTip(Status, ex.Message);
            _session.Suspend();
            ShowFromTray();
        }
        finally { _checkingLegacy = false; }
    }

    private async Task Run(Func<Task> action, bool opensEditor = false)
    {
        if (_busy || _closed || !Workspace.IsEnabled) return;
        _busy = true;
        // The modal editor already disables its owner. No data is written until Save verifies the lease.
        if (!opensEditor) Workspace.IsEnabled = false;
        Status.Text = Get("Busy");
        try
        {
            if (!opensEditor)
            {
                await Task.Run(_session.Verify);
                if (_closed || LegacyConflict) return;
            }
            await action();
            if (Status.Text == Get("Busy")) Status.Text = Get("Ready");
        }
        catch (Exception ex)
        {
            ReportError(ex.Message);
            if (IsVisible && WindowState != WindowState.Minimized)
                await PromptWindow.Info(this, "Error", ex.Message);
        }
        finally
        {
            _busy = false;
            Workspace.IsEnabled = !LegacyConflict;
        }
    }

    private async void OnWindowKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.S || e.KeyModifiers != KeyModifiers.Control || Tabs.SelectedIndex != 1 || _busy) return;
        e.Handled = true;
        await EnsureSettingsPanel().SaveSettingsAsync();
    }

    private void UpdateThemeIcon()
    {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        ThemeIcon.Data = Geometry.Parse(dark
            ? "M12,0 L15,4 L20,4 L20,9 L24,12 L20,15 L20,20 L15,20 L12,24 L9,20 L4,20 L4,15 L0,12 L4,9 L4,4 L9,4 Z"
            : "M10,1 A11,11 0 1 0 23,14 A10,10 0 0 1 10,1 Z");
        ToolTip.SetTip(ThemeButton, Get(dark ? "ThemeLight" : "ThemeDark"));
    }

    private void ToggleTheme(object? sender, RoutedEventArgs e)
    {
        var next = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        Application.Current!.RequestedThemeVariant = next;
        _themeOverride = next;
        _settingsPanel?.SetTheme(next);
    }

    private void ToggleLanguage(object? sender, RoutedEventArgs e)
    {
        ChangeLanguage(!Strings.English);
        _localeOverride = Strings.English;
        _settingsPanel?.SetLocale(Strings.English);
        UpdateGame();
        RefreshHistory();
    }

    private void ChangeLanguage(bool english)
    {
        SetLanguage(Application.Current!, english);
        LocalizeTray();
        Language.Content = english ? "RU" : "EN";
        UpdateThemeIcon();
        Status.Text = Get("Ready");
    }

    private void ApplyAppearance()
    {
        var settings = _session.Settings;
        Application.Current!.RequestedThemeVariant = settings.Theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
        ChangeLanguage(AppSettingsPanel.IsEnglish(settings.Language));
        _themeOverride = null;
        _localeOverride = null;
        _settingsPanel?.LoadSettings(settings);
    }

    private Task ApplySettings(AppSettings settings) => Run(async () =>
    {
        var next = settings.WithGames(_session.Settings.Games);
        if (!string.Equals(next.BackupRootFolder, _session.Settings.BackupRootFolder, PathRules.Comparison) &&
            !await PromptWindow.Ask(this, "GroupStorage", string.Format(Get("NewLocation"), next.BackupRootFolder), "ApplySettings")) return;
        next.MainWindow = _session.Settings.MainWindow;
        var previous = _session.Settings.QuickBackupHotkey;
        var changed = next.QuickBackupHotkey != previous;
        try
        {
            if (changed && !RegisterShortcut(next.QuickBackupHotkey))
                throw new InvalidOperationException(string.Format(Get("HotkeyUnavailable"), next.QuickBackupHotkey));
            await Task.Run(() => _session.Save(next));
        }
        catch
        {
            if (changed) RegisterShortcut(previous);
            throw;
        }
        ApplyAppearance();
        UpdateGame();
        RefreshHistory();
        Status.Text = Get("SettingsSaved");
    });

    private async void Export() => await Run(async () =>
    {
        var path = await Pickers.Export(this);
        if (path == null) return;
        await Task.Run(() => _session.Export(path));
        Status.Text = string.Format(Get("ExportProfilesSuccess"), path);
    });

    private async void Import() => await Run(async () =>
    {
        if (_session.Running != null) throw new InvalidOperationException(Get("AlreadyRunning"));
        var path = await Pickers.Open(this, "ImportProfilesTitle", zip: true);
        if (path == null) return;
        var profiles = await Task.Run(() => _session.Transfer.ReadProfiles(path));
        if (!await PromptWindow.Ask(this, "ImportProfiles", string.Format(Get("ImportWarning"), profiles.Count), "ImportProfiles")) return;
        var games = _session.Settings.Games.ToList();
        var map = new Dictionary<Guid, Guid>();
        foreach (var profile in profiles)
        {
            var id = profile.Id;
            var old = games.FirstOrDefault(g => g.Id == id) ??
                      games.FirstOrDefault(g => string.Equals(g.Name, profile.Name, StringComparison.OrdinalIgnoreCase));
            if (old != null)
            {
                if (!await PromptWindow.Ask(this, "ImportProfiles", string.Format(Get("ImportReplace"), old.Name), "ImportProfiles")) continue;
                profile.Id = old.Id;
                games[games.IndexOf(old)] = profile;
            }
            else games.Add(profile);
            map.Add(id, profile.Id);
        }
        if (map.Count == 0) return;
        await Task.Run(() => _session.Import(path, games, map));
        SetGames(map.Values.First());
        Status.Text = string.Format(Get("ImportProfilesSuccess"), map.Count);
    });

    private void SetGames(Guid? id)
    {
        var games = _session.Settings.Games;
        _changingGames = true;
        try
        {
            Games.ItemsSource = games;
            Games.SelectedItem = games.FirstOrDefault(g => g.Id == id) ?? games.FirstOrDefault();
        }
        finally { _changingGames = false; }
        if (Selected != null) Games.ScrollIntoView(Selected);
        UpdateGame();
        RefreshHistory();
    }

    private void SelectGame(object? sender, SelectionChangedEventArgs e)
    {
        if (_changingGames) return;
        UpdateGame();
        RefreshHistory();
    }

    private void UpdateGame()
    {
        if (_closed) return;
        var game = Selected;
        GameTitle.Text = game?.Name ?? Get("NoGameSelected");
        ToolTip.SetTip(GameTitle, game?.Name);
        SavePath.Text = game == null ? "" : Get("SavesLabel") + game.SaveFolder;
        ToolTip.SetTip(SavePath, game?.SaveFolder);
        EmptyGames.IsVisible = Games.ItemCount == 0;
        var active = _session.Running;
        Edit.IsEnabled = Remove.IsEnabled = game != null && active?.Id != game.Id;
        Manual.IsEnabled = Quick.IsEnabled = game != null;
        Running.IsVisible = active != null;
        RunningName.Text = active == null ? "" : Get("GameRunning") + active.Name +
            (active.Enabled ? Get("AutoBackupsActive") : " · " + Get("GameDisabled"));
    }

    private async void RefreshHistory(string? preferredPath = null)
    {
        _historyRequest?.Cancel();
        _historyRequest = null;
        if (_closed) return;
        var game = Selected;
        preferredPath ??= Backup?.Entry.ArchivePath;
        History.ItemsSource = null;
        UpdateActions();
        Summary.Text = "";
        LastAction.Text = "";
        EmptyHistory.IsVisible = game == null;
        if (game == null) return;
        using var request = new CancellationTokenSource();
        _historyRequest = request;
        var token = request.Token;
        try
        {
            var rows = await Task.Run(() => _session.History.GetHistory(game, token)
                .Select(b => new BackupRow(b)).ToArray(), token);
            if (token.IsCancellationRequested) return;
            History.ItemsSource = rows;
            History.SelectedItem = rows.FirstOrDefault(r => r.Entry.ArchivePath == preferredPath) ?? rows.FirstOrDefault();
            EmptyHistory.IsVisible = rows.Length == 0;
            Summary.Text = rows.Length == 0 ? Get("BackupsNone") :
                string.Format(Get("BackupsCount"), rows.Length, BackupRow.Format(rows.Sum(b => b.Entry.SizeBytes)));
            LastAction.Text = rows.Length == 0 ? Get("NeverDone") : Get("Last") + " · " + rows[0].Timestamp;
            UpdateActions();
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) ReportError(ex.Message);
        }
        finally
        {
            if (_historyRequest == request) _historyRequest = null;
        }
    }

    private void SelectBackup(object? sender, SelectionChangedEventArgs e) => UpdateActions();

    private void UpdateActions()
    {
        CompareButton.IsEnabled = Backup != null && History.ItemCount >= 2;
        Delete.IsEnabled = ContentsButton.IsEnabled = FolderButton.IsEnabled = Backup != null;
        Restore.IsEnabled = Backup != null;
        Full.IsChecked = false;
        Full.IsEnabled = Restore.IsEnabled && Selected?.SelectionMode == SaveSelectionMode.WholeFolder;
    }

    private async void AddGame(object? sender, RoutedEventArgs e) => await ShowEditor(null);
    private async void EditGame(object? sender, RoutedEventArgs e) => await ShowEditor(Selected);

    private void PrepareEditor()
    {
        // Only construct the controls. Applying a profile and touching files are separate actions.
        if (_closed || _busy || _editorOpened || _preparedEditor != null || !IsVisible ||
            WindowState == WindowState.Minimized || LegacyConflict) return;
        _preparedEditor = new GameEditorWindow(_session);
        _preparedEditor.Measure(new Size(_preparedEditor.Width, _preparedEditor.Height));
    }

    private Task ShowEditor(GameProfile? original) => Run(async () =>
    {
        _editorOpened = true;
        var editor = _preparedEditor ?? new GameEditorWindow(_session);
        _preparedEditor = null;
        editor.LoadProfile(original);
        var game = await editor.ShowDialog<GameProfile?>(this);
        if (game == null || LegacyConflict) return;
        Workspace.IsEnabled = false;
        var games = _session.Settings.Games.ToList();
        if (original == null) games.Add(game);
        else games[games.IndexOf(original)] = game;
        await Task.Run(() => _session.Save(_session.Settings.WithGames(games)));
        SetGames(game.Id);
        Status.Text = Get("SettingsSaved");
    }, opensEditor: true);

    private async void RemoveGame(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (Selected is not { } game ||
            !await PromptWindow.Ask(this, "Remove", string.Format(Get("ConfirmRemoveGame"), game.Name), "Remove")) return;
        var next = _session.Settings.WithGames(_session.Settings.Games.Where(g => g.Id != game.Id));
        await Task.Run(() => _session.Save(next));
        SetGames(null);
    });

    private async void Play(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (sender is not Button { DataContext: GameProfile game }) return;
        if (_session.Running != null) throw new InvalidOperationException(Get("AlreadyRunning"));
        Games.SelectedItem = game;
        if (OperatingSystem.IsLinux() && !game.LaunchViaSteam && string.IsNullOrWhiteSpace(game.ExecutablePath))
        {
            await PromptWindow.Info(this, "Play", Get("FolderOnly"));
            return;
        }
        await Task.Run(() => _session.Launcher.Start(game));
        Status.Text = string.Format(Get(OperatingSystem.IsLinux() && game.LaunchViaSteam
            ? "SteamPending" : "GameStartedStatus"), game.Name);
    });

    private async void Stop(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (sender is not Button { DataContext: GameProfile game } || _session.Running?.Id != game.Id) return;
        if (await PromptWindow.Ask(this, "Stop", string.Format(Get("StopWarning"), game.Name), "Stop"))
            await Task.Run(() => _session.Launcher.Stop(game));
    });

    private void Refresh(object? sender, RoutedEventArgs e) => RefreshHistory();
    private async void MakeBackup(object? sender, RoutedEventArgs e) => await AddBackup(false);
    private async void QuickBackup(object? sender, RoutedEventArgs e) => await AddBackup(true);

    private Task AddBackup(bool quick, GameProfile? target = null) => Run(async () =>
    {
        if ((target ?? Selected) is not { } game) return;
        Status.Text = Get("CreatingBackup");
        var entry = await Task.Run(() => _session.Create(game, quick));
        if (Selected?.Id == game.Id) RefreshHistory(entry.ArchivePath);
        if (quick && _session.Settings.NotifyQuickBackup)
            Notify(Get("QuickBackupNotifyTitle"), $"{game.Name} · {BackupRow.Format(entry.SizeBytes)}");
        Status.Text = Get(quick ? "QuickBackupCreated" : "BackupCreated") + " · " + BackupRow.Format(entry.SizeBytes);
    });

    private async void ShowContents(object? sender, RoutedEventArgs e) => await Details(false);
    private async void CompareBackups(object? sender, RoutedEventArgs e) => await Details(true);

    private Task Details(bool compare) => Run(async () =>
    {
        Actions.Flyout?.Hide();
        if (Backup is not { } entry) return;
        var rows = History.Items.OfType<BackupRow>().ToArray();
        if (compare && rows.Length < 2) return;
        var window = new BackupDetailsWindow(_session.Inspector, entry, compare ? rows : null);
        await window.ShowDialog(this);
    });

    private async void ShowFolder(object? sender, RoutedEventArgs e) => await Run(() =>
    {
        Actions.Flyout?.Hide();
        if (Backup is { } entry)
            Process.Start(new ProcessStartInfo(Path.GetDirectoryName(entry.Entry.ArchivePath)!) { UseShellExecute = true });
        return Task.CompletedTask;
    });

    private async void DeleteBackup(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        Actions.Flyout?.Hide();
        if (Backup is not { } row || !await PromptWindow.Ask(this, "DeleteBackup",
            string.Format(Get("ConfirmDeleteBackup"), row.Timestamp), "DeleteBackup")) return;
        await Task.Run(() => { _session.Verify(); _session.History.Delete(row.Entry); });
        RefreshHistory();
        Status.Text = Get("BackupDeleted");
    });

    private async void RestoreBackup(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (Selected is not { } game || Backup is not { } row) return;
        var full = Full.IsChecked == true;
        if (_session.Running?.Id == game.Id &&
            !await PromptWindow.Ask(this, "Restore", string.Format(Get("RestoreGameRunning"), game.Name), "Restore")) return;
        var message = string.Format(Get("RestoreConfirm"), row.Timestamp) + "\n\n" + game.SaveFolder;
        if (full) message += "\n\n" + string.Format(Get("FullWarning"), game.SaveFolder);
        if (!await PromptWindow.Ask(this, "Restore", message, "Restore")) return;
        Status.Text = Get("Restoring");
        var result = await Task.Run(() => _session.RestoreGame(game, row.Entry, true, full));
        if (result.SafetyBackupFailed && await PromptWindow.Ask(this, "RestoreError",
            string.Format(Get("UnsafeRestore"), result.Message), "Restore"))
            result = await Task.Run(() => _session.RestoreGame(game, row.Entry, false, full));
        RefreshHistory();
        if (!result.Success) throw new InvalidOperationException(result.Message);
        Status.Text = string.Format(Get("RestoreNotification"), row.Timestamp, result.RestoredFileCount);
        if (_session.Settings.NotifyRestore) Notify(Get("RestoreNotificationTitle"), Status.Text);
    });
}
