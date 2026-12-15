using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveGuard.App.Services;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// ViewModel окна добавления/редактирования игры.
/// </summary>
public sealed partial class GameEditorViewModel : ObservableObject
{
    // Порог, после которого предупреждаем о большом объёме бэкапа (200 МБ).
    private const long LargeBackupThresholdBytes = 200L * 1024 * 1024;

    private readonly ISteamLibraryScanner _steamScanner;
    private readonly IExecutableFinder _executableFinder;
    private readonly IBackupService _backupService;
    private readonly ISaveFolderScanner _saveFolderScanner;
    private readonly IDialogService _dialogs;
    private readonly ILocalizationService _loc;
    private readonly ILogger<GameEditorViewModel> _logger;

    private readonly GameProfile _original;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _gameFolder = string.Empty;

    [ObservableProperty]
    private string _executablePath = string.Empty;

    [ObservableProperty]
    private string _saveFolder = string.Empty;

    [ObservableProperty]
    private SaveSelectionMode _selectionMode = SaveSelectionMode.LatestFile;

    [ObservableProperty]
    private string _fileFilter = string.Empty;

    [ObservableProperty]
    private string _fileExcludeFilter = string.Empty;

    [ObservableProperty]
    private string? _selectedSingleFile;

    [ObservableProperty]
    private int _backupIntervalMinutes = 10;

    [ObservableProperty]
    private int _maxBackups = 5;

    [ObservableProperty]
    private int _maxAgeDays = 7;

    [ObservableProperty]
    private bool _enabled = true;

    [ObservableProperty]
    private bool _validateBackupSize = true;

    [ObservableProperty]
    private int _backupSizeTolerancePercent = 30;

    [ObservableProperty]
    private SteamGame? _selectedSteamGame;

    [ObservableProperty]
    private string? _selectedExecutable;

    [ObservableProperty]
    private bool _launchViaSteam;

    [ObservableProperty]
    private string _steamAppId = string.Empty;

    [ObservableProperty]
    private string _previewSummary = "Папка сохранений не выбрана";

    [ObservableProperty]
    private long _previewTotalSize;

    [ObservableProperty]
    private bool _isPreviewLarge;

    /// <summary>Игры, найденные в библиотеке Steam.</summary>
    public ObservableCollection<SteamGame> SteamGames { get; } = new();

    /// <summary>Кандидаты исполняемых файлов в выбранной папке игры.</summary>
    public ObservableCollection<string> ExecutableCandidates { get; } = new();

    /// <summary>Файлы, которые попадут в следующий бэкап (предпросмотр).</summary>
    public ObservableCollection<SaveFileInfo> PreviewFiles { get; } = new();

    /// <summary>Результат диалога: сохранил ли пользователь изменения.</summary>
    public bool? DialogResult { get; private set; }

    /// <summary>Событие закрытия окна редактора.</summary>
    public event EventHandler<bool>? CloseRequested;

    public GameEditorViewModel(
        GameProfile game,
        ISteamLibraryScanner steamScanner,
        IExecutableFinder executableFinder,
        IBackupService backupService,
        ISaveFolderScanner saveFolderScanner,
        IDialogService dialogs,
        ILocalizationService localization,
        ILogger<GameEditorViewModel> logger)
    {
        _original = game;
        _steamScanner = steamScanner;
        _executableFinder = executableFinder;
        _backupService = backupService;
        _saveFolderScanner = saveFolderScanner;
        _dialogs = dialogs;
        _loc = localization;
        _logger = logger;

        // Копируем значения профиля в редактируемые свойства.
        _name = game.Name;
        _gameFolder = game.GameFolder;
        _executablePath = game.ExecutablePath;
        _saveFolder = game.SaveFolder;
        _selectionMode = game.SelectionMode;
        _fileFilter = game.FileFilter ?? string.Empty;
        _fileExcludeFilter = game.FileExcludeFilter ?? string.Empty;
        _selectedSingleFile = game.SingleFilePath;
        _backupIntervalMinutes = (int)Math.Max(1, game.BackupInterval.TotalMinutes);
        _maxBackups = game.MaxBackups;
        _maxAgeDays = game.MaxAgeDays;
        _enabled = game.Enabled;
        _validateBackupSize = game.ValidateBackupSize;
        _backupSizeTolerancePercent = game.BackupSizeTolerancePercent;
        _launchViaSteam = game.LaunchViaSteam;
        _steamAppId = game.SteamAppId ?? string.Empty;
        _previewSummary = string.IsNullOrWhiteSpace(_saveFolder) ? _loc["PreviewNoFolder"] : "";
        _requiresPreview = string.IsNullOrWhiteSpace(game.Name) || string.IsNullOrWhiteSpace(_saveFolder);
    }

    /// <summary>Заголовок окна (добавление или редактирование).</summary>
    public string WindowTitle =>
        string.IsNullOrEmpty(_original.Name) ? _loc["WindowAddGame"] : _loc["WindowSettings"];

    /// <summary>Показывать ли поле маски (режим «по маске»).</summary>
    public bool IsFilterMode => SelectionMode == SaveSelectionMode.Filter;

    /// <summary>Показывать ли поле одного файла (режим «один файл»).</summary>
    public bool IsSingleFileMode => SelectionMode == SaveSelectionMode.SingleFile;

    [RelayCommand]
    private async Task ScanSteam()
    {
        try
        {
            SteamGames.Clear();
            var games = await Task.Run(() => _steamScanner.ScanInstalledGames());
            foreach (var game in games)
            {
                SteamGames.Add(game);
            }

            if (SteamGames.Count == 0)
            {
                _dialogs.ShowInfo(_loc["SteamNoneFound"]);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сканирования Steam");
            _dialogs.ShowError(_loc.Format("SteamScanError", ex.Message));
        }
    }

    [RelayCommand]
    private void BrowseGameFolder()
    {
        var folder = _dialogs.PickFolder(_loc["BrowseGameFolder"], GameFolder);
        if (folder is null)
        {
            return;
        }

        GameFolder = folder;
    }

    [RelayCommand]
    private void BrowseSaveFolder()
    {
        var folder = _dialogs.PickFolder(_loc["BrowseSaveFolder"], SaveFolder);
        if (folder is not null)
        {
            SaveFolder = folder;
        }
    }

    [RelayCommand]
    private async Task FindSaveFolders()
    {
        try
        {
            var candidates = await Task.Run(() => _saveFolderScanner.FindCandidates(Name, GameFolder));
            foreach (var candidate in candidates)
            {
                var preview = await Task.Run(() => _backupService.GetBackupFilePreview(new GameProfile
                {
                    SaveFolder = candidate,
                    SelectionMode = SaveSelectionMode.WholeFolder,
                }));
                var sample = string.Join(", ", preview.Take(3).Select(file => file.RelativePath));

                if (_dialogs.Confirm(
                        _loc.Format("SaveFolderCandidateConfirm", candidate, preview.Count, sample),
                        _loc["SaveFolderCandidateTitle"]))
                {
                    SaveFolder = candidate;
                    return;
                }
            }

            _dialogs.ShowInfo(_loc["SaveFolderCandidateNone"]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка поиска папок сохранений");
            _dialogs.ShowError(_loc.Format("SaveFolderSearchError", ex.Message));
        }
    }

    [RelayCommand]
    private void BrowseExecutable()
    {
        var file = _dialogs.PickFile(
            _loc["BrowseExecutable"],
            _loc["ExecutableFilter"],
            GameFolder);

        if (file is not null)
        {
            ExecutablePath = file;
        }
    }

    /// <summary>
    /// Выбирает конкретный файл сохранения (режим «один файл»).
    /// </summary>
    [RelayCommand]
    private void PickSaveFile()
    {
        var file = _dialogs.PickFile(
            _loc["PickSaveFile"],
            _loc["AllFilesFilter"],
            SaveFolder);

        if (file is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(SaveFolder) &&
            file.StartsWith(Path.TrimEndingDirectorySeparator(SaveFolder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            SelectedSingleFile = Path.GetRelativePath(SaveFolder, file);
        }
        else
        {
            SaveFolder = Path.GetDirectoryName(file) ?? SaveFolder;
            SelectedSingleFile = Path.GetFileName(file);
        }

        SelectionMode = SaveSelectionMode.SingleFile;
        RefreshPreview();
    }

    [RelayCommand]
    private void RefreshPreview() => _ = UpdatePreviewAsync();

    private CancellationTokenSource? _preview;
    private CancellationTokenSource? _executables;
    private int _previewCount;
    private bool _requiresPreview;
    [ObservableProperty] private string _exeStatus = string.Empty;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _previewPending;
    private bool CanSave() => !PreviewPending;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            _dialogs.ShowError(_loc["ErrNameRequired"]);
            return;
        }

        if (string.IsNullOrWhiteSpace(ExecutablePath))
        {
            _dialogs.ShowError(_loc["ErrExeRequired"]);
            return;
        }

        if (LaunchViaSteam && string.IsNullOrWhiteSpace(SteamAppId))
        {
            _dialogs.ShowError(_loc["ErrSteamIdRequired"]);
            return;
        }

        if (string.IsNullOrWhiteSpace(SaveFolder))
        {
            _dialogs.ShowError(_loc["ErrSaveFolderRequired"]);
            return;
        }

        if (SelectionMode == SaveSelectionMode.Filter && string.IsNullOrWhiteSpace(FileFilter))
        {
            _dialogs.ShowError(_loc["ErrFilterRequired"]);
            return;
        }

        if (SelectionMode == SaveSelectionMode.SingleFile && string.IsNullOrWhiteSpace(SelectedSingleFile))
        {
            _dialogs.ShowError(_loc["ErrSingleFileRequired"]);
            return;
        }

        if (_requiresPreview && PreviewFiles.Count == 0)
        {
            _dialogs.ShowError(_loc["ErrNoFiles"]);
            return;
        }

        if (IsPreviewLarge && !_dialogs.Confirm(
                _loc.Format(
                    "LargeBackupConfirm",
                    MainViewModel.FormatSize(PreviewTotalSize),
                    _previewCount)))
        {
            return;
        }

        // Переносим значения обратно в профиль.
        _original.Name = Name.Trim();
        _original.GameFolder = GameFolder.Trim();
        _original.ExecutablePath = ExecutablePath.Trim();
        _original.SaveFolder = SaveFolder.Trim();
        _original.SelectionMode = SelectionMode;
        _original.FileFilter = string.IsNullOrWhiteSpace(FileFilter) ? null : FileFilter.Trim();
        _original.FileExcludeFilter = string.IsNullOrWhiteSpace(FileExcludeFilter)
            ? null
            : FileExcludeFilter.Trim();
        _original.SingleFilePath = string.IsNullOrWhiteSpace(SelectedSingleFile) ? null : SelectedSingleFile;
        _original.BackupInterval = TimeSpan.FromMinutes(Math.Max(1, BackupIntervalMinutes));
        _original.MaxBackups = Math.Max(0, MaxBackups);
        _original.MaxAgeDays = Math.Max(0, MaxAgeDays);
        _original.Enabled = Enabled;
        _original.ValidateBackupSize = ValidateBackupSize;
        _original.BackupSizeTolerancePercent = Math.Clamp(BackupSizeTolerancePercent, 0, 99);
        _original.LaunchViaSteam = LaunchViaSteam;
        _original.SteamAppId = string.IsNullOrWhiteSpace(SteamAppId) ? null : SteamAppId.Trim();

        Close(true);
    }

    [RelayCommand]
    private void Cancel() => Close(false);

    partial void OnSelectedSteamGameChanged(SteamGame? value)
    {
        if (value is null)
        {
            return;
        }

        Name = value.Name;
        if (GameFolder != value.InstallFolder) ExecutablePath = string.Empty;
        GameFolder = value.InstallFolder;
        SteamAppId = value.AppId;
        LaunchViaSteam = true;
    }

    partial void OnGameFolderChanged(string value) => RefreshExecutableCandidates();

    partial void OnSaveFolderChanged(string value) => RefreshPreview();

    partial void OnSelectionModeChanged(SaveSelectionMode value)
    {
        OnPropertyChanged(nameof(IsFilterMode));
        OnPropertyChanged(nameof(IsSingleFileMode));
        RefreshPreview();
    }

    partial void OnFileFilterChanged(string value) => RefreshPreview();

    partial void OnFileExcludeFilterChanged(string value) => RefreshPreview();

    partial void OnSelectedSingleFileChanged(string? value) => RefreshPreview();

    private async Task UpdatePreviewAsync()
    {
        _requiresPreview = true;
        _preview?.Cancel();
        using var request = new CancellationTokenSource();
        _preview = request;
        PreviewPending = true;
        try
        {
            PreviewFiles.Clear();
            IsPreviewLarge = false;
            PreviewTotalSize = 0;

            if (string.IsNullOrWhiteSpace(SaveFolder))
            {
                PreviewSummary = _loc["PreviewNoFolder"];
                return;
            }

            // Собираем временный профиль из текущих значений для предпросмотра.
            var probe = new GameProfile
            {
                SaveFolder = SaveFolder,
                SelectionMode = SelectionMode,
                FileFilter = string.IsNullOrWhiteSpace(FileFilter) ? null : FileFilter.Trim(),
                FileExcludeFilter = string.IsNullOrWhiteSpace(FileExcludeFilter)
                    ? null
                    : FileExcludeFilter.Trim(),
                SingleFilePath = string.IsNullOrWhiteSpace(SelectedSingleFile) ? null : SelectedSingleFile,
            };

            PreviewSummary = _loc["Scanning"];
            var token = request.Token;
            await Task.Delay(400, token);
            var result = await Task.Run(() =>
            {
                if (!Directory.Exists(probe.SaveFolder)) throw new DirectoryNotFoundException(probe.SaveFolder);
                var files = _backupService.GetBackupFilePreview(probe, token);
                return (files.Count, Size: files.Sum(f => f.SizeBytes), Rows: files.Take(100).ToArray());
            }, token);
            token.ThrowIfCancellationRequested();
            foreach (var file in result.Rows) PreviewFiles.Add(file);
            _previewCount = result.Count;
            PreviewTotalSize = result.Size;
            IsPreviewLarge = PreviewTotalSize > LargeBackupThresholdBytes;
            PreviewSummary = result.Count == 0 ? _loc["PreviewNone"]
                : _loc.Format("PreviewSummary", result.Count, MainViewModel.FormatSize(result.Size))
                  + (result.Count > 100 ? _loc["FirstHundred"] : "");
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested) PreviewSummary = _loc.Format("SaveFolderSearchError", ex.Message);
        }
        finally
        {
            if (_preview == request)
            {
                _preview = null;
                PreviewPending = false;
            }
        }
    }

    [RelayCommand]
    private void RefreshExecutableCandidates() => _ = ScanExecutablesAsync();

    private async Task ScanExecutablesAsync()
    {
        _executables?.Cancel();
        using var request = new CancellationTokenSource();
        _executables = request;
        var folder = GameFolder;
        var token = request.Token;
        ExeStatus = _loc["Scanning"];
        try
        {
            await Task.Delay(400, token);
            var paths = await Task.Run(() => _executableFinder.FindCandidates(folder, token), token);
            token.ThrowIfCancellationRequested();
            var previous = ExecutablePath;
            ExecutableCandidates.Clear();
            foreach (var path in paths) ExecutableCandidates.Add(path);
            ExecutablePath = string.IsNullOrWhiteSpace(previous) ? paths.FirstOrDefault() ?? "" : previous;
            ExeStatus = paths.Count == 0 ? _loc["NoExe"] : "";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) ExeStatus = ex.Message;
        }
        finally
        {
            if (_executables == request) _executables = null;
        }
    }

    public void CancelScans()
    {
        _preview?.Cancel();
        _executables?.Cancel();
    }

    private void Close(bool result)
    {
        DialogResult = result;
        CloseRequested?.Invoke(this, result);
    }
}
