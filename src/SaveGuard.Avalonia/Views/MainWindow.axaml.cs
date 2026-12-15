using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Preview;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly PreviewSession _session = new();
    private GameProfile? Selected => Games.SelectedItem as GameProfile;
    private Guid? _running;

    public MainWindow()
    {
        InitializeComponent();
        Games.ItemsSource = _session.Games;
        Games.SelectedIndex = 0;
        ActualThemeVariantChanged += (_, _) => UpdateThemeIcon();
        UpdateThemeIcon();
    }

    private void UpdateThemeIcon()
    {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        ThemeIcon.Data = Geometry.Parse(dark
            ? "M12,0 L15,4 L20,4 L20,9 L24,12 L20,15 L20,20 L15,20 L12,24 L9,20 L4,20 L4,15 L0,12 L4,9 L4,4 L9,4 Z"
            : "M10,1 A11,11 0 1 0 23,14 A10,10 0 0 1 10,1 Z");
        ToolTip.SetTip(ThemeButton, Get(dark ? "ThemeLight" : "ThemeDark"));
    }

    private void ToggleTheme(object? sender, RoutedEventArgs e) =>
        Application.Current!.RequestedThemeVariant = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
    private void DarkTheme(object? sender, RoutedEventArgs e) => Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
    private void LightTheme(object? sender, RoutedEventArgs e) => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    private void ToggleLanguage(object? sender, RoutedEventArgs e) => ChangeLanguage(!Strings.English);
    private void English(object? sender, RoutedEventArgs e) => ChangeLanguage(true);
    private void Russian(object? sender, RoutedEventArgs e) => ChangeLanguage(false);

    private void ChangeLanguage(bool english)
    {
        SetLanguage(Application.Current!, english);
        Language.Content = english ? "RU" : "EN";
        UpdateThemeIcon();
        Status.Text = Get("Ready");
        History.ItemsSource = null;
        RefreshDetails();
    }

    private void SelectGame(object? sender, SelectionChangedEventArgs e) => RefreshDetails();

    private void RefreshDetails()
    {
        var game = Selected;
        GameTitle.Text = game?.Name ?? Get("NoGameSelected");
        ToolTip.SetTip(GameTitle, game?.Name);
        SavePath.Text = game == null ? "" : Get("SavesLabel") + game.SaveFolder;
        ToolTip.SetTip(SavePath, game?.SaveFolder);
        EmptyGames.IsVisible = _session.Games.Count == 0;
        Edit.IsEnabled = Remove.IsEnabled = Manual.IsEnabled = Quick.IsEnabled = game != null;
        var active = _session.Games.FirstOrDefault(g => g.Id == _running);
        Running.IsVisible = active != null;
        RunningName.Text = Get("Playing") + " · " + active?.Name;
        var rows = game == null ? null : _session.History(game);
        var selected = History.SelectedItem;
        History.ItemsSource = rows;
        History.SelectedItem = selected is SampleBackup item && rows?.Contains(item) == true ? item : rows?.FirstOrDefault();
        Summary.Text = rows is { Count: > 0 }
            ? string.Format(Get("BackupsCount"), rows.Count, $"{rows.Sum(b => b.Size)} {Get("MiB")}")
            : Get("BackupsNone");
        LastAction.Text = rows is { Count: > 0 } ? Get("Last") + " · " + rows[0].Timestamp : Get("NeverDone");
        EmptyHistory.IsVisible = rows is not { Count: > 0 };
        UpdateActions();
    }

    private void SelectBackup(object? sender, SelectionChangedEventArgs e) => UpdateActions();

    private void UpdateActions()
    {
        Delete.IsEnabled = History.SelectedItem != null;
        Restore.IsEnabled = History.SelectedItem is SampleBackup { Reason: not BackupReason.Quick };
        Full.IsChecked = false;
        Full.IsEnabled = Restore.IsEnabled && Selected?.SelectionMode == SaveSelectionMode.WholeFolder;
    }

    private async void AddGame(object? sender, RoutedEventArgs e) => await ShowEditor(null);
    private async void EditGame(object? sender, RoutedEventArgs e)
    {
        if (Selected is { } game) await ShowEditor(game);
    }

    private async Task ShowEditor(GameProfile? original)
    {
        var game = await new GameEditorWindow(original).ShowDialog<GameProfile?>(this);
        if (game == null) return;
        if (original == null) _session.Games.Add(game);
        else _session.Games[_session.Games.IndexOf(original)] = game;
        Games.SelectedItem = game;
        Games.ScrollIntoView(game);
        RefreshDetails();
        Status.Text = Get("DemoOnly");
    }

    private void RemoveGame(object? sender, RoutedEventArgs e)
    {
        if (Selected == null) return;
        int index = Games.SelectedIndex;
        if (_running == Selected.Id) _running = null;
        _session.Remove(Selected);
        Games.SelectedIndex = Math.Min(index, _session.Games.Count - 1);
        RefreshDetails();
        Status.Text = Get("DemoOnly");
    }

    private void Play(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: GameProfile game }) return;
        _running = game.Id;
        Games.SelectedItem = game;
        RefreshDetails();
        Status.Text = Get("Playing") + " · " + game.Name;
    }

    private void Stop(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: GameProfile game } || _running != game.Id) return;
        _running = null;
        RefreshDetails();
        Status.Text = Get("Stopped") + " · " + game.Name;
    }

    private void Refresh(object? sender, RoutedEventArgs e) => RefreshDetails();
    private void MakeBackup(object? sender, RoutedEventArgs e) => AddBackup(BackupReason.Manual);
    private void QuickBackup(object? sender, RoutedEventArgs e) => AddBackup(BackupReason.Quick);

    private void AddBackup(BackupReason reason)
    {
        if (Selected == null) return;
        var entry = _session.AddBackup(Selected, reason);
        RefreshDetails();
        History.SelectedItem = entry;
        Status.Text = Get("Demo") + " · " + entry.File;
    }

    private void DeleteBackup(object? sender, RoutedEventArgs e)
    {
        if (Selected == null || History.SelectedItem is not SampleBackup entry) return;
        Actions.Flyout?.Hide();
        _session.History(Selected).Remove(entry);
        RefreshDetails();
        Status.Text = Get("DemoOnly");
    }

    private void RestoreBackup(object? sender, RoutedEventArgs e)
    {
        if (History.SelectedItem is not SampleBackup entry) return;
        var mode = Full.IsChecked == true ? Get("FullRestore") : Get("Restore");
        AddBackup(BackupReason.PreRestore);
        Status.Text = $"{Get("RestoreDemo")} · {mode} · {entry.File}";
    }
}
