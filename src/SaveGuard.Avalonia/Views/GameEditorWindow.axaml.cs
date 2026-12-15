using System.IO.Enumeration;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Preview;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class GameEditorWindow : Window
{
    private static readonly SaveSelectionMode[] Modes =
        [SaveSelectionMode.LatestFile, SaveSelectionMode.SingleFile, SaveSelectionMode.Filter, SaveSelectionMode.WholeFolder];
    private readonly GameProfile[] _library = PreviewSession.Library();
    private readonly GameProfile _original;
    private readonly DateTime _sampleTime = DateTime.Now;
    private GameProfile Example => _library[Math.Max(0, Steam.SelectedIndex)];
    private SaveSelectionMode Selection => Modes[Math.Max(0, Mode.SelectedIndex)];

    public GameEditorWindow() : this(null) { }

    public GameEditorWindow(GameProfile? profile)
    {
        InitializeComponent();
        Title = Get(profile == null ? "WindowAddGame" : "WindowSettings");
        _original = profile ?? new GameProfile();
        Steam.ItemsSource = _library.Select(g => g.Name).ToArray();
        Mode.ItemsSource = new[] { Get("ModeLatest"), Get("ModeSingle"), Get("ModeFilter"), Get("ModeWhole") };
        Steam.SelectedIndex = Array.FindIndex(_library, g => g.SteamAppId == _original.SteamAppId);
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
        foreach (var field in new[] { Include, Exclude, SingleFile, Saves })
            field.TextChanged += (_, _) => UpdateFiles();
        UpdateFiles();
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

    private void ShowSteam(object? sender, RoutedEventArgs e) => Steam.IsDropDownOpen = true;

    private void SteamSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (Steam.SelectedIndex >= 0) LoadGame(Example);
    }

    private static readonly string[] SampleFiles = ["slot_01.sav", "slot_02.sav", "profile.dat"];

    private async Task PickExample(TextBox field, string titleKey, IEnumerable<string> options)
    {
        var path = await PromptWindow.Pick(this, titleKey, options.Distinct().ToArray());
        if (path != null) field.Text = path;
    }

    private async void ExampleFolder(object? sender, RoutedEventArgs e) =>
        await PickExample(Folder, "BrowseGameFolder", _library.Select(g => g.GameFolder).Prepend(Example.GameFolder));

    private void RefreshExe(object? sender, RoutedEventArgs e) =>
        Executable.Text = _library.FirstOrDefault(g => g.GameFolder == Folder.Text)?.ExecutablePath ?? Example.ExecutablePath;

    private async void ExampleExe(object? sender, RoutedEventArgs e) =>
        await PickExample(Executable, "BrowseExecutable", _library.Select(g => g.ExecutablePath).Prepend(Example.ExecutablePath));

    private async void ExampleSaves(object? sender, RoutedEventArgs e) =>
        await PickExample(Saves, "BrowseSaveFolder", _library.Select(g => g.SaveFolder).Prepend(Example.SaveFolder));

    private async void ExampleFile(object? sender, RoutedEventArgs e) =>
        await PickExample(SingleFile, "PickSaveFile", SampleFiles);

    private void RefreshFiles(object? sender, RoutedEventArgs e) => UpdateFiles();

    private void ChangeMode(object? sender, SelectionChangedEventArgs e)
    {
        IncludeRow.IsVisible = ExcludeRow.IsVisible = Selection == SaveSelectionMode.Filter;
        SingleRow.IsVisible = Selection == SaveSelectionMode.SingleFile;
        UpdateFiles();
    }

    private static bool Matches(string? masks, string file) =>
        (masks ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(mask => FileSystemName.MatchesSimpleExpression(mask, file, ignoreCase: true));

    private void UpdateFiles()
    {
        string[] files = string.IsNullOrWhiteSpace(Saves.Text) ? [] : Selection switch
        {
            SaveSelectionMode.LatestFile => [SampleFiles[0]],
            SaveSelectionMode.SingleFile => string.IsNullOrWhiteSpace(SingleFile.Text) ? [] : [SingleFile.Text],
            SaveSelectionMode.Filter => SampleFiles.Where(f => Matches(Include.Text, f) && !Matches(Exclude.Text, f)).ToArray(),
            _ => SampleFiles
        };
        Files.ItemsSource = files.Select((file, index) => new SampleFile(
            file, $"6 {Get("MB")}", _sampleTime.AddMinutes(-12 * index).ToString("dd.MM.yyyy HH:mm:ss"))).ToArray();
        FileSummary.Text = string.Format(Get("PreviewSummary"), files.Length, $"{files.Length * 6} {Get("MB")}");
    }

    private string? ValidationError()
    {
        if (string.IsNullOrWhiteSpace(GameName.Text)) return "ErrNameRequired";
        if (string.IsNullOrWhiteSpace(Executable.Text)) return "ErrExeRequired";
        if (ViaSteam.IsChecked == true && string.IsNullOrWhiteSpace(SteamId.Text)) return "ErrSteamIdRequired";
        if (string.IsNullOrWhiteSpace(Saves.Text)) return "ErrSaveFolderRequired";
        if (Selection == SaveSelectionMode.Filter && string.IsNullOrWhiteSpace(Include.Text)) return "ErrFilterRequired";
        if (Selection == SaveSelectionMode.SingleFile && string.IsNullOrWhiteSpace(SingleFile.Text)) return "ErrSingleFileRequired";
        if (new[] { Interval, Age, Limit, Tolerance }.Any(field =>
                field.Value is not { } value || value != decimal.Truncate(value))) return "Numbers";
        return null;
    }

    private void Save(object? sender, RoutedEventArgs e)
    {
        if (ValidationError() is { } error)
        {
            Message.Foreground = Brushes.IndianRed;
            Message.Text = Get(error);
            return;
        }

        Close(new GameProfile
        {
            Id = _original.Id,
            Name = GameName.Text!.Trim(),
            GameFolder = Folder.Text?.Trim() ?? "",
            ExecutablePath = Executable.Text!.Trim(),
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
