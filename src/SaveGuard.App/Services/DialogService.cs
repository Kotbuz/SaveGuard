using System.IO;
using System.Windows;
using Microsoft.Win32;
using SaveGuard.App.ViewModels;
using SaveGuard.App.Views;

namespace SaveGuard.App.Services;

/// <summary>
/// Реализация диалогов на основе WPF.
/// </summary>
public sealed class DialogService : IDialogService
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

    public bool EditGame(GameEditorViewModel viewModel)
    {
        var window = new GameEditorWindow
        {
            DataContext = viewModel,
            Owner = Application.Current.MainWindow,
        };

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
