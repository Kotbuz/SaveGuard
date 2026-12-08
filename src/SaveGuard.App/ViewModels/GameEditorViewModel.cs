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
    private readonly ISteamLibraryScanner _steamScanner;
    private readonly IExecutableFinder _executableFinder;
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
    private string _fileFilter = string.Empty;

    [ObservableProperty]
    private int _backupIntervalMinutes = 10;

    [ObservableProperty]
    private int _maxBackups = 5;

    [ObservableProperty]
    private int _maxAgeDays = 7;

    [ObservableProperty]
    private bool _enabled = true;

    [ObservableProperty]
    private SteamGame? _selectedSteamGame;

    [ObservableProperty]
    private string? _selectedExecutable;

    /// <summary>Игры, найденные в библиотеке Steam.</summary>
    public ObservableCollection<SteamGame> SteamGames { get; } = new();

    /// <summary>Кандидаты исполняемых файлов в выбранной папке игры.</summary>
    public ObservableCollection<string> ExecutableCandidates { get; } = new();

    /// <summary>Результат диалога: сохранил ли пользователь изменения.</summary>
    public bool? DialogResult { get; private set; }

    /// <summary>Событие закрытия окна редактора.</summary>
    public event EventHandler<bool>? CloseRequested;

    public GameEditorViewModel(
        GameProfile game,
        ISteamLibraryScanner steamScanner,
        IExecutableFinder executableFinder,
        IDialogService dialogs,
        ILogger<GameEditorViewModel> logger)
    {
        _original = game;
        _steamScanner = steamScanner;
        _executableFinder = executableFinder;
        _dialogs = dialogs;
        _logger = logger;

        // Копируем значения профиля в редактируемые свойства.
        _name = game.Name;
        _gameFolder = game.GameFolder;
        _executablePath = game.ExecutablePath;
        _saveFolder = game.SaveFolder;
        _fileFilter = game.FileFilter ?? string.Empty;
        _backupIntervalMinutes = (int)Math.Max(1, game.BackupInterval.TotalMinutes);
        _maxBackups = game.MaxBackups;
        _maxAgeDays = game.MaxAgeDays;
        _enabled = game.Enabled;

        if (!string.IsNullOrEmpty(_gameFolder))
        {
            RefreshExecutableCandidates();
        }
    }

    /// <summary>Заголовок окна (добавление или редактирование).</summary>
    public string WindowTitle =>
        string.IsNullOrEmpty(_original.Name) ? "Добавить игру" : "Настройки игры";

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

        if (string.IsNullOrWhiteSpace(SaveFolder))
        {
            _dialogs.ShowError("Укажите папку сохранений.");
            return;
        }

        // Переносим значения обратно в профиль.
        _original.Name = Name.Trim();
        _original.GameFolder = GameFolder.Trim();
        _original.ExecutablePath = ExecutablePath.Trim();
        _original.SaveFolder = SaveFolder.Trim();
        _original.FileFilter = string.IsNullOrWhiteSpace(FileFilter) ? null : FileFilter.Trim();
        _original.BackupInterval = TimeSpan.FromMinutes(Math.Max(1, BackupIntervalMinutes));
        _original.MaxBackups = Math.Max(0, MaxBackups);
        _original.MaxAgeDays = Math.Max(0, MaxAgeDays);
        _original.Enabled = Enabled;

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
        RefreshExecutableCandidates();
    }

    partial void OnGameFolderChanged(string value) => RefreshExecutableCandidates();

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
