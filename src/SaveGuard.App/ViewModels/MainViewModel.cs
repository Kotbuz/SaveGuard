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
/// ViewModel главного окна: список игр, история бэкапов и действия.
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly IConfigStore _configStore;
    private readonly IBackupService _backupService;
    private readonly IBackupHistoryService _historyService;
    private readonly IGameEditorViewModelFactory _editorFactory;
    private readonly IDialogService _dialogs;
    private readonly ILogger<MainViewModel> _logger;

    private readonly AppSettings _settings;

    [ObservableProperty]
    private string _title = "SaveGuard";

    [ObservableProperty]
    private GameProfile? _selectedGame;

    [ObservableProperty]
    private BackupEntry? _selectedBackup;

    [ObservableProperty]
    private string _statusText = "Готово";

    /// <summary>Список игр.</summary>
    public ObservableCollection<GameProfile> Games { get; } = new();

    /// <summary>История бэкапов выбранной игры.</summary>
    public ObservableCollection<BackupEntry> Backups { get; } = new();

    /// <summary>Есть ли выбранная игра (для доступности кнопок).</summary>
    public bool HasSelectedGame => SelectedGame is not null;

    /// <summary>Есть ли выбранный бэкап.</summary>
    public bool HasSelectedBackup => SelectedBackup is not null;

    public MainViewModel(
        IConfigStore configStore,
        IBackupService backupService,
        IBackupHistoryService historyService,
        IGameEditorViewModelFactory editorFactory,
        IDialogService dialogs,
        ILogger<MainViewModel> logger)
    {
        _configStore = configStore;
        _backupService = backupService;
        _historyService = historyService;
        _editorFactory = editorFactory;
        _dialogs = dialogs;
        _logger = logger;

        _settings = _configStore.Load();
        LoadGames();
        _logger.LogDebug("MainViewModel создан, игр загружено: {Count}", Games.Count);
    }

    [RelayCommand]
    private void AddGame()
    {
        var game = new GameProfile();
        var editor = _editorFactory.Create(game);

        if (_dialogs.EditGame(editor))
        {
            Games.Add(game);
            _settings.Games.Add(game);
            SaveSettings();
            SelectedGame = game;
        }
    }

    [RelayCommand]
    private void EditGame()
    {
        if (SelectedGame is null)
        {
            return;
        }

        var editor = _editorFactory.Create(SelectedGame);
        if (_dialogs.EditGame(editor))
        {
            SaveSettings();
            RefreshSelectedGame();
        }
    }

    [RelayCommand]
    private void RemoveGame()
    {
        if (SelectedGame is null)
        {
            return;
        }

        if (!_dialogs.Confirm(
                $"Удалить игру \"{SelectedGame.Name}\" из списка?\n" +
                "Файлы бэкапов на диске останутся."))
        {
            return;
        }

        _settings.Games.Remove(SelectedGame);
        Games.Remove(SelectedGame);
        SaveSettings();
        SelectedGame = Games.FirstOrDefault();
    }

    [RelayCommand]
    private void CreateBackup()
    {
        if (SelectedGame is null)
        {
            return;
        }

        RunBackup(() => _backupService.CreateBackup(SelectedGame, BackupReason.Manual), "Бэкап создан");
    }

    [RelayCommand]
    private void CreateQuickBackup()
    {
        if (SelectedGame is null)
        {
            return;
        }

        RunBackup(() => _backupService.CreateQuickBackup(SelectedGame), "Быстрый бэкап создан");
    }

    [RelayCommand]
    private void DeleteBackup()
    {
        if (SelectedGame is null || SelectedBackup is null)
        {
            return;
        }

        if (!_dialogs.Confirm($"Удалить бэкап от {SelectedBackup.CreatedUtc.ToLocalTime():g}?"))
        {
            return;
        }

        try
        {
            _historyService.Delete(SelectedBackup);
            RefreshHistory();
            StatusText = "Бэкап удалён";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка удаления бэкапа");
            _dialogs.ShowError($"Не удалось удалить бэкап:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private void RefreshHistory()
    {
        Backups.Clear();
        if (SelectedGame is null)
        {
            return;
        }

        foreach (var entry in _historyService.GetHistory(SelectedGame))
        {
            Backups.Add(entry);
        }
    }

    partial void OnSelectedGameChanged(GameProfile? value)
    {
        OnPropertyChanged(nameof(HasSelectedGame));
        RefreshHistory();
    }

    partial void OnSelectedBackupChanged(BackupEntry? value) =>
        OnPropertyChanged(nameof(HasSelectedBackup));

    private void RunBackup(Func<BackupEntry> action, string successMessage)
    {
        try
        {
            StatusText = "Создание бэкапа...";
            var entry = action();
            RefreshHistory();
            SelectedBackup = Backups.FirstOrDefault(b => b.ArchivePath == entry.ArchivePath);
            StatusText = $"{successMessage}: {Path.GetFileName(entry.ArchivePath)} ({FormatSize(entry.SizeBytes)})";
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Бэкап не создан");
            _dialogs.ShowError(ex.Message);
            StatusText = "Бэкап не создан";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка создания бэкапа");
            _dialogs.ShowError($"Не удалось создать бэкап:\n{ex.Message}");
            StatusText = "Ошибка бэкапа";
        }
    }

    private void LoadGames()
    {
        Games.Clear();
        foreach (var game in _settings.Games)
        {
            Games.Add(game);
        }

        SelectedGame = Games.FirstOrDefault();
    }

    private void RefreshSelectedGame()
    {
        var index = SelectedGame is null ? -1 : Games.IndexOf(SelectedGame);
        if (index >= 0)
        {
            // Заменяем элемент, чтобы обновить привязки списка.
            var game = Games[index];
            Games[index] = game;
            SelectedGame = Games[index];
        }
    }

    private void SaveSettings()
    {
        try
        {
            _configStore.Save(_settings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось сохранить настройки");
            _dialogs.ShowError($"Не удалось сохранить настройки:\n{ex.Message}");
        }
    }

    internal static string FormatSize(long bytes)
    {
        string[] units = { "Б", "КБ", "МБ", "ГБ" };
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.#} {units[unit]}";
    }
}
