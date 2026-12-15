using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveGuard.App.Services;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.App.ViewModels;

public sealed record BackupOption(BackupEntry Entry, string Label);

public sealed class BackupDetailRow
{
    public string RelativePath { get; init; } = string.Empty;

    public string Change { get; init; } = string.Empty;

    public string PreviousSize { get; init; } = string.Empty;

    public string CurrentSize { get; init; } = string.Empty;
}

public sealed partial class BackupDetailsViewModel : ObservableObject
{
    private readonly IBackupArchiveInspector _inspector;
    private readonly ILocalizationService _localization;
    private readonly IDialogService _dialogs;
    private readonly ILogger<BackupDetailsViewModel> _logger;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private bool _isComparison;

    [ObservableProperty]
    private BackupOption? _previousBackup;

    [ObservableProperty]
    private BackupOption? _currentBackup;

    [ObservableProperty]
    private string _statusText = string.Empty;

    public ObservableCollection<BackupOption> Backups { get; } = new();

    public ObservableCollection<BackupDetailRow> Files { get; } = new();

    public BackupDetailsViewModel(
        IBackupArchiveInspector inspector,
        ILocalizationService localization,
        IDialogService dialogs,
        ILogger<BackupDetailsViewModel> logger)
    {
        _inspector = inspector;
        _localization = localization;
        _dialogs = dialogs;
        _logger = logger;
    }

    public async Task ShowContentsAsync(BackupEntry backup)
    {
        IsComparison = false;
        Title = _localization.Format("BackupContentsTitle", Path.GetFileName(backup.ArchivePath));
        Files.Clear();

        foreach (var file in await Task.Run(() => _inspector.GetFiles(backup)))
        {
            Files.Add(new BackupDetailRow
            {
                RelativePath = file.RelativePath,
                CurrentSize = MainViewModel.FormatSize(file.SizeBytes),
            });
        }

        StatusText = _localization.Format("BackupContentsCount", Files.Count);
    }

    public void PrepareComparison(IReadOnlyList<BackupEntry> backups, BackupEntry selected)
    {
        IsComparison = true;
        Title = _localization["BackupCompareTitle"];
        Backups.Clear();
        foreach (var backup in backups.OrderByDescending(item => item.CreatedUtc))
        {
            Backups.Add(new BackupOption(backup, Path.GetFileName(backup.ArchivePath)));
        }

        PreviousBackup = Backups.FirstOrDefault(item => item.Entry.Id == selected.Id);
        CurrentBackup = Backups.FirstOrDefault(item => item.Entry.Id != selected.Id);
        CompareCommand.Execute(null);
    }

    [RelayCommand]
    private async Task Compare()
    {
        Files.Clear();
        if (PreviousBackup is null || CurrentBackup is null)
        {
            StatusText = _localization["SelectTwoBackups"];
            return;
        }

        try
        {
            var previous = PreviousBackup.Entry;
            var current = CurrentBackup.Entry;
            var changes = await Task.Run(() => _inspector.Compare(previous, current));
            if (previous != PreviousBackup?.Entry || current != CurrentBackup?.Entry) return;
            foreach (var change in changes)
            {
                Files.Add(new BackupDetailRow
                {
                    RelativePath = change.RelativePath,
                    Change = _localization["BackupFileChangeType_" + change.ChangeType],
                    PreviousSize = change.PreviousSizeBytes is { } oldSize
                        ? MainViewModel.FormatSize(oldSize)
                        : _localization["NotAvailable"],
                    CurrentSize = change.CurrentSizeBytes is { } newSize
                        ? MainViewModel.FormatSize(newSize)
                        : _localization["NotAvailable"],
                });
            }

            StatusText = _localization.Format("BackupCompareCount", Files.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось сравнить выбранные бэкапы");
            StatusText = _localization.Format("BackupReadError", ex.Message);
            _dialogs.ShowError(StatusText);
        }
    }
}
