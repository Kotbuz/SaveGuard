using SaveGuard.Core;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Services;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class GameEditorWindow : Window
{
    private static readonly SaveSelectionMode[] Modes =
        [SaveSelectionMode.LatestFile, SaveSelectionMode.SingleFile, SaveSelectionMode.Filter, SaveSelectionMode.WholeFolder];
    private readonly DesktopSession _session = null!;
    private GameProfile _original = null!;
    private readonly CancellationTokenSource _lifetime = new();
    private IReadOnlyList<SteamGame> _library = [];
    private CancellationTokenSource? _files;
    private CancellationTokenSource? _exe;
    private string? _lastFolder;
    private (string?, SaveSelectionMode, string?, string?, string?) _lastSelection;
    private bool _ready;
    private bool _needsPreview;
    private int _count;
    private long _total;
    private SaveSelectionMode Selection => Modes[Math.Max(0, Mode.SelectedIndex)];

    public GameEditorWindow() => InitializeComponent();

    internal GameEditorWindow(DesktopSession session) : this()
    {
        _session = session;
        Closed += (_, _) => _lifetime.Cancel();
    }

    internal void LoadProfile(GameProfile? profile)
    {
        Title = Get(profile == null ? "WindowAddGame" : "WindowSettings");
        _original = profile ?? new GameProfile();
        _needsPreview = profile == null;
        Mode.ItemsSource = new[] { Get("ModeLatest"), Get("ModeSingle"), Get("ModeFilter"), Get("ModeWhole") };
        LoadGame(_original);
        Include.Text = _original.FileFilter;
        Exclude.Text = _original.FileExcludeFilter;
        SingleFile.Text = _original.SingleFilePath;
        Mode.SelectedIndex = Array.IndexOf(Modes, _original.SelectionMode);
        Interval.Value = (decimal)_original.BackupInterval.TotalMinutes;
        Limit.Value = _original.MaxBackups;
        Age.Value = _original.MaxAgeDays;
        Validate.IsChecked = _original.ValidateBackupSize;
        Tolerance.Value = _original.BackupSizeTolerancePercent;
        EnabledBox.IsChecked = _original.Enabled;
        _lastFolder = Folder.Text;
        _lastSelection = CurrentSelection();
        foreach (var field in new[] { Include, Exclude, SingleFile, Saves })
            field.TextChanged += (_, _) => QueuePreview();
        Folder.TextChanged += (_, _) =>
        {
            if (_lastFolder == Folder.Text) return;
            _lastFolder = Folder.Text;
            _ = FindExecutables(false);
        };
        _ready = true;
    }

    private void LoadGame(GameProfile game)
    {
        GameName.Text = game.Name;
        Folder.Text = game.GameFolder;
        Executable.Text = game.ExecutablePath;
        Saves.Text = game.SaveFolder;
        ViaSteam.IsChecked = game.LaunchViaSteam;
        SteamId.Text = game.SteamAppId;
    }

    private async Task Run(Func<Task> operation)
    {
        try
        {
            Message.Text = Get("Busy");
            await operation();
            if (Message.Text == Get("Busy")) Message.Text = "";
        }
        catch (Exception ex) { Message.Text = ex.Message; }
    }

    private async void ShowSteam(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        var games = await Task.Run(_session.Steam.ScanInstalledGames);
        if (_lifetime.IsCancellationRequested) return;
        _library = games;
        Steam.ItemsSource = games.Select(g => g.Name).ToArray();
        if (games.Count == 0) Message.Text = Get("SteamNoneFound");
        else Steam.IsDropDownOpen = true;
    });

    private void SteamSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (Steam.SelectedIndex < 0 || Steam.SelectedIndex >= _library.Count) return;
        var game = _library[Steam.SelectedIndex];
        GameName.Text = game.Name;
        ViaSteam.IsChecked = true;
        SteamId.Text = game.AppId;
        if (Folder.Text != game.InstallFolder) Executable.Text = "";
        Folder.Text = game.InstallFolder;
    }

    private async void BrowseFolder(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (await Pickers.Folder(this, "BrowseGameFolder") is { } path)
        {
            if (Folder.Text != path) Executable.Text = "";
            Folder.Text = path;
        }
    });

    private async void BrowseExe(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (await Pickers.Open(this, "BrowseExecutable", Folder.Text) is { } path)
        {
            _exe?.Cancel();
            Executable.Text = path;
            if (string.IsNullOrWhiteSpace(Folder.Text)) Folder.Text = Path.GetDirectoryName(path);
        }
    });

    private async void BrowseSaves(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        if (await Pickers.Folder(this, "BrowseSaveFolder") is { } path) Saves.Text = path;
    });

    private async void BrowseFile(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        var path = await Pickers.Open(this, "PickSaveFile", Saves.Text);
        if (path == null) return;
        var root = Saves.Text;
        if (string.IsNullOrWhiteSpace(root) ||
            !path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, PathRules.Comparison))
            Saves.Text = Path.GetDirectoryName(path);
        SingleFile.Text = Path.GetRelativePath(Saves.Text!, path);
    });

    private async void FindSaves(object? sender, RoutedEventArgs e) => await Run(async () =>
    {
        var name = GameName.Text ?? "";
        var folder = Folder.Text ?? "";
        var appId = SteamId.Text?.Trim();
        var candidates = await Task.Run(() => _session.Saves.FindCandidates(name, folder, appId));
        if (_lifetime.IsCancellationRequested) return;
        if (candidates.Count == 0) Message.Text = Get("SaveFolderCandidateNone");
        else if (await PromptWindow.Pick(this, "SaveFolderCandidateTitle", candidates.ToArray()) is { } path)
            Saves.Text = path;
    });

    private async void RefreshExe(object? sender, RoutedEventArgs e) => await FindExecutables(true);

    private async Task FindExecutables(bool choose)
    {
        _exe?.Cancel();
        if (!choose && OperatingSystem.IsLinux() && ViaSteam.IsChecked == true) return;
        var folder = Folder.Text;
        if (string.IsNullOrWhiteSpace(folder)) return;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _exe = request;
        var token = request.Token;
        try
        {
            Message.Text = Get("Scanning");
            if (!choose) await Task.Delay(400, token);
            var results = await Task.Run(() => _session.Executables.FindCandidates(folder, token), token);
            token.ThrowIfCancellationRequested();
            Message.Text = results.Count == 0 ? Get("NoExe") : "";
            if (results.Count == 0) return;
            if (choose)
            {
                if (await PromptWindow.Pick(this, "BrowseExecutable", results.ToArray()) is { } path)
                    Executable.Text = path;
            }
            else if (string.IsNullOrWhiteSpace(Executable.Text)) Executable.Text = results[0];
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { if (!token.IsCancellationRequested) Message.Text = ex.Message; }
        finally { if (_exe == request) _exe = null; }
    }

    private void ChangeMode(object? sender, SelectionChangedEventArgs e)
    {
        IncludeRow.IsVisible = ExcludeRow.IsVisible = Selection == SaveSelectionMode.Filter;
        SingleRow.IsVisible = Selection == SaveSelectionMode.SingleFile;
        QueuePreview();
    }

    private (string?, SaveSelectionMode, string?, string?, string?) CurrentSelection() =>
        (Saves.Text, Selection, Include.Text, Exclude.Text, SingleFile.Text);

    private void QueuePreview()
    {
        if (!_ready || CurrentSelection() == _lastSelection) return;
        _lastSelection = CurrentSelection();
        _ = PreviewAsync(true);
    }

    private async void RefreshFiles(object? sender, RoutedEventArgs e) => await PreviewAsync(false);

    private async Task PreviewAsync(bool delay)
    {
        _files?.Cancel();
        using var request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _files = request;
        var token = request.Token;
        _needsPreview = true;
        _count = 0;
        Files.ItemsSource = null;
        FileSummary.Text = Get("Scanning");
        SaveButton.IsEnabled = false;
        var probe = new GameProfile
        {
            SaveFolder = Saves.Text?.Trim() ?? "", SelectionMode = Selection,
            FileFilter = Include.Text, FileExcludeFilter = Exclude.Text, SingleFilePath = SingleFile.Text
        };
        try
        {
            if (delay) await Task.Delay(400, token);
            var result = await Task.Run(() =>
            {
                var files = _session.Backups.GetBackupFilePreview(probe, token);
                return (files.Count, Size: files.Sum(f => f.SizeBytes), Rows: files.Take(100).ToArray());
            }, token);
            token.ThrowIfCancellationRequested();
            _count = result.Count;
            _total = result.Size;
            Files.ItemsSource = result.Rows.Select(f => new FilePreview(f.RelativePath, BackupRow.Format(f.SizeBytes),
                f.LastWriteUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"))).ToArray();
            FileSummary.Text = _count == 0 ? Get("PreviewNone") :
                string.Format(Get("PreviewSummary"), _count, BackupRow.Format(_total)) + (_count > 100 ? Get("FirstHundred") : "");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) { Message.Text = ex.Message; FileSummary.Text = Get("Error"); }
        }
        finally
        {
            if (_files == request) { _files = null; SaveButton.IsEnabled = true; }
        }
    }

    private string? ValidationError()
    {
        if (string.IsNullOrWhiteSpace(GameName.Text)) return "ErrNameRequired";
        if (OperatingSystem.IsWindows() && string.IsNullOrWhiteSpace(Executable.Text)) return "ErrExeRequired";
        if (OperatingSystem.IsLinux() && ViaSteam.IsChecked == true &&
            (!uint.TryParse(SteamId.Text?.Trim(), out var id) || id == 0 ||
             !SteamId.Text!.Trim().All(char.IsAsciiDigit) || !Path.IsPathFullyQualified(Folder.Text ?? "")))
            return "SteamRequired";
        if (ViaSteam.IsChecked == true && string.IsNullOrWhiteSpace(SteamId.Text)) return "ErrSteamIdRequired";
        if (string.IsNullOrWhiteSpace(Saves.Text)) return "ErrSaveFolderRequired";
        if (Selection == SaveSelectionMode.Filter && string.IsNullOrWhiteSpace(Include.Text)) return "ErrFilterRequired";
        if (Selection == SaveSelectionMode.SingleFile && string.IsNullOrWhiteSpace(SingleFile.Text)) return "ErrSingleFileRequired";
        if (new[] { Interval, Age, Limit, Tolerance }.Any(field =>
                field.Value is not { } value || value != decimal.Truncate(value))) return "Numbers";
        return null;
    }

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (CurrentSelection() != _lastSelection)
        {
            _lastSelection = CurrentSelection();
            await PreviewAsync(false);
        }
        if (_files != null || _lifetime.IsCancellationRequested) return;
        if (ValidationError() is { } error)
        {
            Message.Foreground = Brushes.IndianRed;
            Message.Text = Get(error);
            return;
        }

        if (_needsPreview && _count == 0)
        {
            Message.Text = Get("ErrNoFiles");
            return;
        }
        if (_needsPreview && _total > 200L * 1024 * 1024 &&
            !await PromptWindow.Ask(this, "Save", string.Format(Get("LargeBackupConfirm"),
                BackupRow.Format(_total), _count), "Save")) return;
        Close(new GameProfile
        {
            Id = _original.Id,
            Name = GameName.Text!.Trim(),
            GameFolder = Folder.Text?.Trim() ?? "",
            ExecutablePath = Executable.Text?.Trim() ?? "",
            LaunchArguments = _original.LaunchArguments,
            LaunchViaSteam = ViaSteam.IsChecked == true,
            SteamAppId = SteamId.Text?.Trim(),
            SaveFolder = Saves.Text!.Trim(),
            SelectionMode = Selection,
            FileFilter = Include.Text,
            FileExcludeFilter = Exclude.Text,
            SingleFilePath = SingleFile.Text,
            BackupInterval = TimeSpan.FromMinutes((double)Interval.Value!.Value),
            MaxBackups = (int)Limit.Value!.Value,
            MaxAgeDays = (int)Age.Value!.Value,
            ValidateBackupSize = Validate.IsChecked == true,
            BackupSizeTolerancePercent = (int)Tolerance.Value!.Value,
            Enabled = EnabledBox.IsChecked == true
        });
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
