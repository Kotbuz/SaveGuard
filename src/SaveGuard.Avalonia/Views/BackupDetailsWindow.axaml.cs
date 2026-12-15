using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Desktop.Services;
using static SaveGuard.Desktop.Strings;

namespace SaveGuard.Desktop.Views;

public sealed record FileRow(string Path, string Description, IBrush Color, string Before, string After)
{
    public int Span => Before.Length == 0 ? 2 : 1;
}

public partial class BackupDetailsWindow : Window
{
    private readonly IReadOnlyList<BackupRow> _backups = [];

    private readonly IBackupArchiveInspector? _inspector;
    private int _request;

    public BackupDetailsWindow() => InitializeComponent();

    internal BackupDetailsWindow(IBackupArchiveInspector inspector, BackupRow selected, IReadOnlyList<BackupRow>? history) : this()
    {
        _inspector = inspector;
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
            Opened += async (_, _) =>
            {
                try
                {
                    Summary.Text = Get("Busy");
                    var files = await Task.Run(() => inspector.GetFiles(selected.Entry));
                    Rows.ItemsSource = files.Select(file => new FileRow(file.RelativePath,
                        file.LastWriteUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),
                        Brush("FgSecondary"), "", Size(file.SizeBytes))).ToArray();
                    Summary.Text = string.Format(Get("BackupContentsCount"), files.Count);
                }
                catch (Exception ex) { Summary.Text = ex.Message; }
            };
            return;
        }

        Title = Get("BackupCompareTitle");
        var labels = history.Select(b => $"{b.Timestamp} · {b.Type}").ToArray();
        Previous.ItemsSource = Current.ItemsSource = labels;
        int index = Array.IndexOf(history.ToArray(), selected);
        Current.SelectedIndex = Math.Min(index, history.Count - 2);
        Previous.SelectedIndex = Current.SelectedIndex + 1;
        Opened += (_, _) => DisplayComparison();
    }

    private static IBrush Brush(string key)
    {
        var app = App.Current!;
        return app.TryGetResource(key, app.ActualThemeVariant, out var value) && value is IBrush brush
            ? brush : Brushes.Gray;
    }

    private static string Size(long? bytes) => bytes is long size ? BackupRow.Format(size) : "—";

    private void SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _request++;
        Rows.ItemsSource = null;
        Compare.IsEnabled = Previous.SelectedIndex >= 0 && Current.SelectedIndex >= 0 &&
                            Previous.SelectedIndex != Current.SelectedIndex;
        Summary.Text = Compare.IsEnabled ? "" : Get("SameBackup");
    }

    private void CompareFiles(object? sender, RoutedEventArgs e) => DisplayComparison();

    private async void DisplayComparison()
    {
        if (!Compare.IsEnabled || _inspector == null) return;
        var previous = _backups[Previous.SelectedIndex].Entry;
        var current = _backups[Current.SelectedIndex].Entry;
        var request = ++_request;
        Summary.Text = Get("Busy");
        IReadOnlyList<BackupFileChange> changes;
        try { changes = await Task.Run(() => _inspector.Compare(previous, current)); }
        catch (Exception ex)
        {
            if (_request == request) Summary.Text = ex.Message;
            return;
        }
        if (_request != request) return;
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
