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
    private readonly IDialogService _dialogs;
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
        IDialogService dialogs,
        ILogger<GameEditorViewModel> logger)
    {
        _original = game;
        _steamScanner = steamScanner;
        _executableFinder = executableFinder;
        _backupService = backupService;
        _dialogs = dialogs;
        _logger = logger;

        // Копируем значения профиля в редактируемые свойства.
        _name = game.Name;
        _gameFolder = game.GameFolder;
        _executablePath = game.ExecutablePath;
        _saveFolder = game.SaveFolder;
        _selectionMode = game.SelectionMode;
        _fileFilter = game.FileFilter ?? string.Empty;
        _selectedSingleFile = game.SingleFilePath;
        _backupIntervalMinutes = (int)Math.Max(1, game.BackupInterval.TotalMinutes);
        _maxBackups = game.MaxBackups;
        _maxAgeDays = game.MaxAgeDays;
        _enabled = game.Enabled;
        _validateBackupSize = game.ValidateBackupSize;
        _backupSizeTolerancePercent = game.BackupSizeTolerancePercent;
        _launchViaSteam = game.LaunchViaSteam;
        _steamAppId = game.SteamAppId ?? string.Empty;

        if (!string.IsNullOrEmpty(_gameFolder))
        {
            RefreshExecutableCandidates();
        }

        RefreshPreview();
    }

    /// <summary>Заголовок окна (добавление или редактирование).</summary>
    public string WindowTitle =>
        string.IsNullOrEmpty(_original.Name) ? "Добавить игру" : "Настройки игры";

    /// <summary>Показывать ли поле маски (режим «по маске»).</summary>
    public bool IsFilterMode => SelectionMode == SaveSelectionMode.Filter;

    /// <summary>Показывать ли поле одного файла (режим «один файл»).</summary>
    public bool IsSingleFileMode => SelectionMode == SaveSelectionMode.SingleFile;

    [RelayCommand]
    private void ScanSteam()
    {
        try
        {
            SteamGames.Clear();
            var games = _steamScanner.ScanInstalledGames();
            foreach (var game in games)
            {
                SteamGames.Add(game);
            }

            if (SteamGames.Count == 0)
            {
                _dialogs.ShowInfo(
                    "Игры в библиотеке Steam не найдены.\n" +
                    "Можно указать папку игры вручную.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сканирования Steam");
            _dialogs.ShowError($"Не удалось просканировать Steam:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private void BrowseGameFolder()
    {
        var folder = _dialogs.PickFolder("Выберите папку игры", GameFolder);
        if (folder is null)
        {
            return;
        }

        GameFolder = folder;
        RefreshExecutableCandidates();
    }

    [RelayCommand]
    private void BrowseSaveFolder()
    {
        var folder = _dialogs.PickFolder("Выберите папку сохранений", SaveFolder);
        if (folder is not null)
        {
            SaveFolder = folder;
        }
    }

    [RelayCommand]
    private void BrowseExecutable()
    {
        var file = _dialogs.PickFile(
            "Выберите исполняемый файл игры",
            "Исполняемые файлы (*.exe)|*.exe",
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
            "Выберите файл сохранения",
            "Все файлы (*.*)|*.*",
            SaveFolder);

        if (file is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(SaveFolder) &&
            file.StartsWith(SaveFolder, StringComparison.OrdinalIgnoreCase))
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
    private void RefreshPreview() => UpdatePreview();

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            _dialogs.ShowError("Укажите название игры.");
            return;
        }

        if (string.IsNullOrWhiteSpace(ExecutablePath))
        {
            _dialogs.ShowError("Укажите исполняемый файл игры.");
            return;
        }

        if (LaunchViaSteam && string.IsNullOrWhiteSpace(SteamAppId))
        {
            _dialogs.ShowError(
                "Для запуска через Steam укажите Steam AppID.\n" +
                "Его можно выбрать, добавив игру из библиотеки Steam.");
            return;
        }

        if (string.IsNullOrWhiteSpace(SaveFolder))
        {
            _dialogs.ShowError("Укажите папку сохранений.");
            return;
        }

        if (SelectionMode == SaveSelectionMode.Filter && string.IsNullOrWhiteSpace(FileFilter))
        {
            _dialogs.ShowError("Укажите маску файлов (например, *.sav) или выберите другой режим.");
            return;
        }

        if (SelectionMode == SaveSelectionMode.SingleFile && string.IsNullOrWhiteSpace(SelectedSingleFile))
        {
            _dialogs.ShowError("Выберите файл сохранения.");
            return;
        }

        if (PreviewFiles.Count == 0)
        {
            _dialogs.ShowError(
                "По заданным условиям не найдено ни одного файла сохранений.\n" +
                "Проверьте папку и режим выбора.");
            return;
        }

        if (IsPreviewLarge && !_dialogs.Confirm(
                $"Бэкап будет большим: {MainViewModel.FormatSize(PreviewTotalSize)} " +
                $"({PreviewFiles.Count} файлов).\n" +
                "Для игр с историей сохранений (например, Factorio) лучше выбрать " +
                "«только последний файл» или «по маске».\n\nПродолжить?"))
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
        GameFolder = value.InstallFolder;
        _original.SteamAppId = value.AppId;
        SteamAppId = value.AppId;
        LaunchViaSteam = true;
        RefreshExecutableCandidates();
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

    partial void OnSelectedSingleFileChanged(string? value) => RefreshPreview();

    private void UpdatePreview()
    {
        PreviewFiles.Clear();

        if (string.IsNullOrWhiteSpace(SaveFolder) || !Directory.Exists(SaveFolder))
        {
            PreviewSummary = "Папка сохранений не выбрана или не существует";
            PreviewTotalSize = 0;
            IsPreviewLarge = false;
            return;
        }

        // Собираем временный профиль из текущих значений для предпросмотра.
        var probe = new GameProfile
        {
            SaveFolder = SaveFolder,
            SelectionMode = SelectionMode,
            FileFilter = string.IsNullOrWhiteSpace(FileFilter) ? null : FileFilter.Trim(),
            SingleFilePath = string.IsNullOrWhiteSpace(SelectedSingleFile) ? null : SelectedSingleFile,
        };

        var files = _backupService.GetBackupFilePreview(probe);
        foreach (var file in files)
        {
            PreviewFiles.Add(file);
        }

        PreviewTotalSize = files.Sum(f => f.SizeBytes);
        IsPreviewLarge = PreviewTotalSize > LargeBackupThresholdBytes;

        PreviewSummary = files.Count == 0
            ? "Файлы сохранений не найдены"
            : $"В бэкап войдёт файлов: {files.Count} ({MainViewModel.FormatSize(PreviewTotalSize)})";
    }

    private void RefreshExecutableCandidates()
    {
        ExecutableCandidates.Clear();

        if (string.IsNullOrWhiteSpace(GameFolder) || !Directory.Exists(GameFolder))
        {
            return;
        }

        foreach (var candidate in _executableFinder.FindCandidates(GameFolder))
        {
            ExecutableCandidates.Add(candidate);
        }

        // Если путь к exe ещё не задан — подставляем лучшего кандидата.
        if (string.IsNullOrWhiteSpace(ExecutablePath) && ExecutableCandidates.Count > 0)
        {
            ExecutablePath = ExecutableCandidates[0];
        }
    }

    private void Close(bool result)
    {
        DialogResult = result;
        CloseRequested?.Invoke(this, result);
    }
}
