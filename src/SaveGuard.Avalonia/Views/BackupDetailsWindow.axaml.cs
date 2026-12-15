using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using SaveGuard.Core;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Preview;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public sealed record FileRow(string Path, string Description, IBrush Color, string Before, string After)
{
    public int Span => Before.Length == 0 ? 2 : 1;
}

public partial class BackupDetailsWindow : Window
{
    private readonly IReadOnlyList<SampleBackup> _backups = [];

    public BackupDetailsWindow() => InitializeComponent();

    internal BackupDetailsWindow(SampleBackup selected, IReadOnlyList<SampleBackup>? history) : this()
    {
        _backups = history ?? [];
        FileTitle.IsVisible = history == null;
        ControlsRow.IsVisible = history != null;

        if (history == null)
        {
            Title = Get("BackupContents");
            FileTitle.Text = string.Format(Get("BackupContentsTitle"), selected.File);
            ChangeHeader.Text = Get("ColModified");
            BeforeHeader.IsVisible = false;
            AfterHeader.Text = Get("ColSize");
            Rows.ItemsSource = selected.Files.Select(file => new FileRow(file.RelativePath,
                file.LastWriteUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),
                Brush("FgSecondary"), "", Size(file.SizeBytes))).ToArray();
            Summary.Text = string.Format(Get("BackupContentsCount"), selected.Files.Count);
            return;
        }

        Title = Get("BackupCompareTitle");
        var labels = history.Select(b => $"{b.Timestamp} · {b.Type}").ToArray();
        Previous.ItemsSource = Current.ItemsSource = labels;
        int index = Array.IndexOf(history.ToArray(), selected);
        Current.SelectedIndex = Math.Min(index, history.Count - 2);
        Previous.SelectedIndex = Current.SelectedIndex + 1;
        DisplayComparison();
    }

    private static IBrush Brush(string key)
    {
        var app = App.Current!;
        return app.TryGetResource(key, app.ActualThemeVariant, out var value) && value is IBrush brush
            ? brush : Brushes.Gray;
    }

    private static string Size(long? bytes) => bytes switch
    {
        null => "—",
        < 1048576 => $"{bytes / 1024} {Get("KB")}",
        _ => $"{bytes / 1048576d:0.##} {Get("MB")}"
    };

    private void SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        Rows.ItemsSource = null;
        Compare.IsEnabled = Previous.SelectedIndex >= 0 && Current.SelectedIndex >= 0 &&
                            Previous.SelectedIndex != Current.SelectedIndex;
        Summary.Text = Compare.IsEnabled ? "" : Get("SameBackup");
    }

    private void CompareFiles(object? sender, RoutedEventArgs e) => DisplayComparison();

    private void DisplayComparison()
    {
        if (!Compare.IsEnabled) return;
        var changes = ArchiveComparison.Compare(_backups[Previous.SelectedIndex].Files, _backups[Current.SelectedIndex].Files);
        Rows.ItemsSource = changes.Select(change => new FileRow(
            change.RelativePath, Get("BackupFileChangeType_" + change.ChangeType),
            Brush(change.ChangeType switch
            {
                BackupFileChangeType.Added => "Success",
                BackupFileChangeType.Removed => "Danger",
                BackupFileChangeType.SizeChanged => "Accent",
                _ => "FgSecondary"
            }), Size(change.PreviousSizeBytes), Size(change.CurrentSizeBytes))).ToArray();
        Summary.Text = string.Format(Get("BackupCompareCount"), changes.Count);
    }

    private void CloseWindow(object? sender, RoutedEventArgs e) => Close();
}
