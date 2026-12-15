using System.IO;
using System.Windows;
using Microsoft.Win32;
using Microsoft.Extensions.Logging;
using SaveGuard.App.ViewModels;
using SaveGuard.App.Views;

namespace SaveGuard.App.Services;

/// <summary>
/// Реализация диалогов на основе WPF.
/// </summary>
public sealed class DialogService(ILogger<DialogService> logger) : IDialogService
{
    public string? PickFolder(string title, string? initialFolder = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
        };

        if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
        {
            dialog.InitialDirectory = initialFolder;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public string? PickFile(string title, string filter, string? initialFolder = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
        };

        if (!string.IsNullOrWhiteSpace(initialFolder) && Directory.Exists(initialFolder))
        {
            dialog.InitialDirectory = initialFolder;
        }

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? SaveFile(string title, string filter, string? suggestedFileName = null)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            FileName = suggestedFileName ?? string.Empty,
            AddExtension = true,
            OverwritePrompt = true,
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private GameEditorWindow? _preparedEditor;
    private bool _editorOpened;

    // Prepare the XAML once while idle, without a profile or filesystem access.
    public void PrepareGameEditor()
    {
        if (_editorOpened || _preparedEditor != null ||
            Application.Current.MainWindow is not { IsVisible: true } owner) return;

        _preparedEditor = new GameEditorWindow { Owner = owner };
        owner.Closed += (_, _) => _preparedEditor = null;
    }

    public bool EditGame(GameEditorViewModel viewModel)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        _editorOpened = true;
        var window = _preparedEditor ?? new GameEditorWindow { Owner = Application.Current.MainWindow };
        _preparedEditor = null;
        window.DataContext = viewModel;

        var creationMs = timer.ElapsedMilliseconds;
        window.ContentRendered += (_, _) => logger.LogInformation(
            "Game editor created in {CreationMs} ms, first render at {TotalMs} ms",
            creationMs, timer.ElapsedMilliseconds);

        viewModel.CloseRequested += (_, result) =>
        {
            window.DialogResult = result;
            window.Close();
        };

        return window.ShowDialog() == true;
    }

    public void ShowBackupDetails(BackupDetailsViewModel viewModel)
    {
        var window = new BackupDetailsWindow
        {
            DataContext = viewModel,
            Owner = Application.Current.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowInfo(string message, string title = "SaveGuard") =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string message, string title = "SaveGuard") =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    public bool Confirm(string message, string title = "SaveGuard") =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
        == MessageBoxResult.Yes;
}
