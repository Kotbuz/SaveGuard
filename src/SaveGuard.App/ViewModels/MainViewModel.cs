using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveGuard.App.Services;
using SaveGuard.Core;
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
    private readonly IBackupArchiveInspector _archiveInspector;
    private readonly IBackupTransferService _backupTransferService;
    private readonly IRestoreService _restoreService;
    private readonly IGameEditorViewModelFactory _editorFactory;
    private readonly IAppSettingsViewModelFactory _settingsFactory;
    private readonly IStartupService _startupService;
    private readonly IGameLauncher _gameLauncher;
    private readonly IBackupScheduler _scheduler;
    private readonly IProcessWatcher _processWatcher;
    private readonly ITrayService _trayService;
    private readonly INotificationService _notifications;
    private readonly IUpdateService _updateService;
    private readonly IThemeService _themeService;
    private readonly ILanguageService _languageService;
    private readonly IAppPaths _appPaths;
    private readonly ILocalizationService _loc;
    private readonly IDialogService _dialogs;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<MainViewModel> _logger;

    private readonly AppSettings _settings;

    // Игра, которая сейчас запущена (для корректной остановки).
    private GameProfile? _runningGame;

    /// <summary>Событие: изменились настройки, требующие применения (горячая клавиша и т.п.).</summary>
    public event EventHandler? SettingsApplied;

    [ObservableProperty]
    private string _title = "SaveGuard";

    [ObservableProperty]
    private GameProfile? _selectedGame;

    [ObservableProperty]
    private BackupEntry? _selectedBackup;

    [ObservableProperty]
    private string _statusText = "Готово";

    /// <summary>Идёт ли сейчас операция (создание бэкапа).</summary>
    [ObservableProperty]
    private bool _isBusy;

    /// <summary>Индикатор активности (для «живой» точки в интерфейсе).</summary>
    [ObservableProperty]
    private bool _isActive;

    /// <summary>Запущена ли сейчас какая-либо игра.</summary>
    [ObservableProperty]
    private bool _isGameRunning;

    /// <summary>Имя запущенной игры (для индикатора).</summary>
    [ObservableProperty]
    private string _runningGameName = string.Empty;

    /// <summary>Текст «последнее действие».</summary>
    [ObservableProperty]
    private string _lastActionText = "Ещё не выполнялось";

    /// <summary>Режим наблюдения за играми, запущенными вне SaveGuard.</summary>
    [ObservableProperty]
    private bool _watchModeEnabled;

    /// <summary>Список игр.</summary>
    public ObservableCollection<GameProfile> Games { get; } = new();

    /// <summary>История бэкапов выбранной игры.</summary>
    public ObservableCollection<BackupEntry> Backups { get; } = new();

    /// <summary>Настройки приложения, отображаемые во вкладке переноса и настроек.</summary>
    public AppSettingsViewModel AppSettings { get; }

    /// <summary>Есть ли выбранная игра (для доступности кнопок).</summary>
    public bool HasSelectedGame => SelectedGame is not null;

    /// <summary>Есть ли выбранный бэкап.</summary>
    [ObservableProperty] private bool _replaceFolder;
    public bool CanReplaceFolder => SelectedGame?.SelectionMode == SaveSelectionMode.WholeFolder;
    public bool HasSelectedBackup => SelectedBackup is not null;

    public bool CanCompareBackups => SelectedBackup is not null && Backups.Count > 1;

    /// <summary>Имя выбранной игры или локализованная заглушка.</summary>
    public string SelectedGameName =>
        SelectedGame?.Name ?? _loc["NoGameSelected"];

    /// <summary>Суммарный размер бэкапов выбранной игры (текстом).</summary>
    public string BackupsSummary =>
        Backups.Count == 0
            ? _loc["BackupsNone"]
            : _loc.Format("BackupsCount", Backups.Count, FormatSize(Backups.Sum(b => b.SizeBytes)));

    /// <summary>Сворачивать ли окно в трей при закрытии.</summary>
    public WindowPlacement? MainWindowPlacement => _settings.MainWindow;

    public void SaveWindowPlacement(WindowPlacement placement)
    {
        if (_settings.MainWindow == placement) return;
        var previous = _settings.MainWindow;
        _settings.MainWindow = placement;
        try
        {
            _configStore.Save(_settings);
        }
        catch (Exception ex)
        {
            _settings.MainWindow = previous;
            _logger.LogWarning(ex, "Failed to save window placement");
        }
    }

    public bool MinimizeToTray => _settings.MinimizeToTray;

    /// <summary>Глобальная горячая клавиша быстрого бэкапа.</summary>
    public string? QuickBackupHotkey => _settings.QuickBackupHotkey;

    /// <summary>Текущая версия приложения.</summary>
    public string AppVersion => _updateService.CurrentVersion;

    /// <summary>Проверять обновления при запуске.</summary>
    public bool CheckUpdatesOnStartup => _settings.CheckUpdatesOnStartup;

    public MainViewModel(
        IConfigStore configStore,
        IBackupService backupService,
        IBackupHistoryService historyService,
        IBackupArchiveInspector archiveInspector,
        IBackupTransferService backupTransferService,
        IRestoreService restoreService,
        IGameEditorViewModelFactory editorFactory,
        IAppSettingsViewModelFactory settingsFactory,
        IStartupService startupService,
        IGameLauncher gameLauncher,
        IBackupScheduler scheduler,
        IProcessWatcher processWatcher,
        ITrayService trayService,
        INotificationService notifications,
        IUpdateService updateService,
        IThemeService themeService,
        ILanguageService languageService,
        IAppPaths appPaths,
        ILocalizationService localization,
        IDialogService dialogs,
        ILoggerFactory loggerFactory,
        ILogger<MainViewModel> logger)
    {
        _configStore = configStore;
        _backupService = backupService;
        _historyService = historyService;
        _archiveInspector = archiveInspector;
        _backupTransferService = backupTransferService;
        _restoreService = restoreService;
        _editorFactory = editorFactory;
        _settingsFactory = settingsFactory;
        _startupService = startupService;
        _gameLauncher = gameLauncher;
        _scheduler = scheduler;
        _processWatcher = processWatcher;
        _trayService = trayService;
        _notifications = notifications;
        _updateService = updateService;
        _themeService = themeService;
        _languageService = languageService;
        _appPaths = appPaths;
        _loc = localization;
        _dialogs = dialogs;
        _loggerFactory = loggerFactory;
        _logger = logger;

        _settings = _configStore.Load();
        _backupService.Compression = _settings.Compression;
        AppSettings = _settingsFactory.Create(_settings);
        _watchModeEnabled = _settings.WatchModeEnabled;
        _statusText = _loc["Ready"];
        _lastActionText = _loc["NeverDone"];
        LoadGames();

        // Подписываемся на события запуска игры и планировщика.
        _gameLauncher.GameStarted += OnGameStarted;
        _gameLauncher.GameStopped += OnGameStopped;
        _scheduler.BackupCreated += OnBackupCreated;
        _scheduler.BackupSkipped += OnBackupSkipped;
        _scheduler.BackupRejected += OnBackupRejected;
        _processWatcher.GameProcessDetected += OnGameStarted;
        _processWatcher.GameProcessExited += OnGameStopped;

        // Настраиваем режим наблюдения согласно настройкам.
        _processWatcher.Configure(_settings.Games, _settings.WatchModeEnabled);

        _logger.LogDebug("MainViewModel создан, игр загружено: {Count}", Games.Count);
    }

    /// <summary>
    /// Тихая проверка обновлений при запуске: при наличии новой версии
    /// показывает уведомление. Вызывается после старта окна.
    /// </summary>
    public async Task CheckUpdatesOnStartupAsync()
    {
        if (!_settings.CheckUpdatesOnStartup || !_updateService.IsInstalled)
        {
            return;
        }

        try
        {
            var update = await _updateService.CheckForUpdatesAsync();
            if (update is not null)
            {
                StatusText = _loc.Format("UpdateAvailable", update.Version);
                _notifications.Notify(
                    NotificationCategory.GameLifecycle,
                    _loc["UpdateAvailableTitle"],
                    _loc.Format("UpdateAvailableMessage", update.Version),
                    force: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Тихая проверка обновлений не удалась");
        }
    }

    [RelayCommand]
    private async Task ApplySettings()
    {
        var viewModel = AppSettings;

        _settings.WatchModeEnabled = viewModel.WatchModeEnabled;
        _settings.MinimizeToTray = viewModel.MinimizeToTray;
        _settings.NotificationsEnabled = viewModel.NotificationsEnabled;
        _settings.NotifyAutoBackup = viewModel.NotifyAutoBackup;
        _settings.NotifyQuickBackup = viewModel.NotifyQuickBackup;
        _settings.NotifyErrors = viewModel.NotifyErrors;
        _settings.NotifyRestore = viewModel.NotifyRestore;
        _settings.NotifyGameLifecycle = viewModel.NotifyGameLifecycle;
        _settings.CheckUpdatesOnStartup = viewModel.CheckUpdatesOnStartup;
        _settings.Theme = viewModel.Theme;
        _settings.Language = viewModel.Language;
        _backupService.Compression = _settings.Compression = viewModel.Compression;
        _settings.StartInTray = viewModel.StartInTray;
        _settings.QuickBackupHotkey = string.IsNullOrWhiteSpace(viewModel.QuickBackupHotkey)
            ? null
            : viewModel.QuickBackupHotkey.Trim();

        var folder = viewModel.BackupsFolder;
        if (!await Task.Run(() => _appPaths.SetBackupsFolder(folder)))
        {
            _dialogs.ShowError(_loc.Format("ErrBackupsFolder", viewModel.BackupsFolder));
            viewModel.BackupsFolder = _appPaths.BackupsFolder;
        }
        _settings.BackupRootFolder = _appPaths.BackupsFolder;

        // Автозапуск — источник истины реестр.
        try
        {
            _startupService.SetEnabled(viewModel.StartWithWindows);
            _settings.StartWithWindows = viewModel.StartWithWindows;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось изменить автозапуск");
            _dialogs.ShowError(_loc.Format("StartupErrorDialog", ex.Message));
            viewModel.StartWithWindows = _startupService.IsEnabled;
        }

        WatchModeEnabled = _settings.WatchModeEnabled;
        var saved = SaveSettings();
        RefreshWatcher();

        // Применяем тему (мгновенно отражается в интерфейсе).
        _themeService.Apply(_settings.Theme);

        // Применяем язык.
        _languageService.Apply(_settings.Language);

        SettingsApplied?.Invoke(this, EventArgs.Empty);

        StatusText = _loc[saved ? "SettingsSaved" : "SettingsSaveFailedStatus"];
    }

    /// <summary>Проверяет наличие обновлений и предлагает установить.</summary>
    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        IsBusy = true;
        IsActive = true;
        StatusText = _loc["CheckingUpdates"];
        try
        {
            var update = await _updateService.CheckForUpdatesAsync();
            if (update is null)
            {
                StatusText = _loc["NoUpdates"];
                _dialogs.ShowInfo(_loc.Format("LatestVersion", _updateService.CurrentVersion));
                return;
            }

            StatusText = _loc.Format("UpdateAvailable", update.Version);
            if (_dialogs.Confirm(
                    _loc.Format("UpdateConfirm", update.Version, _updateService.CurrentVersion)))
            {
                StatusText = _loc["UpdateDownloading"];
                await _updateService.DownloadAndApplyAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка проверки обновлений");
            _dialogs.ShowError(_loc.Format("UpdateCheckError", ex.Message));
            StatusText = _loc["UpdateCheckErrorStatus"];
        }
        finally
        {
            IsBusy = false;
            IsActive = false;
        }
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
            RefreshWatcher();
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
            RefreshWatcher();
        }
    }

    [RelayCommand]
    private void RemoveGame()
    {
        if (SelectedGame is null)
        {
            return;
        }

        if (!_dialogs.Confirm(_loc.Format("ConfirmRemoveGame", SelectedGame.Name)))
        {
            return;
        }

        _settings.Games.Remove(SelectedGame);
        Games.Remove(SelectedGame);
        SaveSettings();
        SelectedGame = Games.FirstOrDefault();
        RefreshWatcher();
    }

    [RelayCommand]
    private async Task ExportProfilesAsync()
    {
        var path = _dialogs.SaveFile(
            _loc["ExportProfilesTitle"],
            _loc["BackupPackageFilter"],
            $"SaveGuard-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.zip");
        if (path is null)
        {
            return;
        }

        IsBusy = true;
        IsActive = true;
        try
        {
            await Task.Run(() => _backupTransferService.Export(path, Games.ToArray()));
            _dialogs.ShowInfo(_loc["ExportProfilesSuccess"]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось экспортировать профили игр");
            _dialogs.ShowError(_loc.Format("TransferError", ex.Message));
        }
        finally
        {
            IsBusy = false;
            IsActive = false;
        }
    }

    [RelayCommand]
    private async Task ImportProfilesAsync()
    {
        var path = _dialogs.PickFile(_loc["ImportProfilesTitle"], _loc["BackupPackageFilter"]);
        if (path is null)
        {
            return;
        }

        IsBusy = true;
        IsActive = true;
        try
        {
            var profiles = await Task.Run(() => _backupTransferService.ReadProfiles(path));
            var selected = new List<(GameProfile Profile, Guid SourceId, Guid? ExistingId)>();
            foreach (var profile in profiles)
            {
                var sourceId = profile.Id;
                var existing = Games.FirstOrDefault(game =>
                    game.Id == sourceId ||
                    string.Equals(game.Name, profile.Name, StringComparison.OrdinalIgnoreCase));
                if (existing is not null &&
                    !_dialogs.Confirm(_loc.Format("ImportProfileConflict", profile.Name)))
                {
                    continue;
                }

                if (existing is not null)
                {
                    profile.Id = existing.Id;
                }

                selected.Add((profile, sourceId, existing?.Id));
            }

            if (selected.Count == 0)
            {
                _dialogs.ShowInfo(_loc["ImportProfilesNone"]);
                return;
            }

            var profileIdMap = selected.ToDictionary(item => item.SourceId, item => item.Profile.Id);
            await Task.Run(() => _backupTransferService.ImportBackups(path, profileIdMap));

            foreach (var item in selected)
            {
                if (item.ExistingId is Guid existingId)
                {
                    var index = _settings.Games.FindIndex(game => game.Id == existingId);
                    if (index >= 0)
                    {
                        _settings.Games[index] = item.Profile;
                        Games[index] = item.Profile;
                    }
                }
                else
                {
                    _settings.Games.Add(item.Profile);
                    Games.Add(item.Profile);
                }
            }

            if (!SaveSettings())
            {
                return;
            }
            RefreshWatcher();
            if (SelectedGame is not null)
            {
                SelectedGame = Games.FirstOrDefault(game => game.Id == SelectedGame.Id);
                RefreshHistory();
            }

            _dialogs.ShowInfo(_loc.Format("ImportProfilesSuccess", selected.Count));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось импортировать профили игр");
            _dialogs.ShowError(_loc.Format("TransferError", ex.Message));
        }
        finally
        {
            IsBusy = false;
            IsActive = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanLaunchGame))]
    private void LaunchGame(GameProfile game)
    {
        if (game is null)
        {
            return;
        }

        SelectedGame = game;
        try
        {
            _gameLauncher.Start(game);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось запустить игру");
            _dialogs.ShowError(_loc.Format("LaunchError", ex.Message));
        }
    }

    [RelayCommand(CanExecute = nameof(CanStopGame))]
    private void StopGame(GameProfile game)
    {
        var runningGame = _runningGame;
        if (game is null || runningGame is null || runningGame.Id != game.Id)
        {
            return;
        }

        SelectedGame = game;
        _gameLauncher.Stop(runningGame);
    }

    private bool CanLaunchGame(GameProfile game) => game is not null && !IsGameRunning;

    private bool CanStopGame(GameProfile game) =>
        game is not null && IsGameRunning && _runningGame?.Id == game.Id;

    [RelayCommand(CanExecute = nameof(CanRunBackup))]
    private async Task CreateBackupAsync()
    {
        var game = SelectedGame!;
        await RunBackupAsync(
            () => _backupService.CreateBackup(game, BackupReason.Manual),
            "BackupCreated");
    }

    [RelayCommand(CanExecute = nameof(CanRunBackup))]
    private async Task CreateQuickBackupAsync()
    {
        var game = SelectedGame!;
        await RunBackupAsync(
            () => _backupService.CreateQuickBackup(game),
            "QuickBackupCreated",
            NotificationCategory.QuickBackup);
    }

    /// <summary>
    /// Выполняет быстрый бэкап выбранной игры. Используется треем и горячей клавишей.
    /// </summary>
    public async Task QuickBackupFromTrayAsync()
    {
        // Если игра запущена — бэкапим именно её.
        var game = _runningGame ?? SelectedGame;
        if (game is null)
        {
            StatusText = _loc["NoGameForQuickBackup"];
            return;
        }

        await RunBackupAsync(
            () => _backupService.CreateQuickBackup(game),
            "QuickBackupCreated",
            NotificationCategory.QuickBackup);
    }

    [RelayCommand]
    private void DeleteBackup()
    {
        if (SelectedGame is null || SelectedBackup is null)
        {
            return;
        }

        if (!_dialogs.Confirm(_loc.Format("ConfirmDeleteBackup", SelectedBackup.CreatedUtc.ToLocalTime().ToString("g"))))
        {
            return;
        }

        var fileName = Path.GetFileName(SelectedBackup.ArchivePath);

        try
        {
            _historyService.Delete(SelectedBackup);
            RefreshHistory();
            StatusText = _loc["BackupDeleted"];
            LastActionText = _loc.Format("BackupDeletedLast", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка удаления бэкапа");
            _dialogs.ShowError(_loc.Format("DeleteBackupError", ex.Message));
        }
    }

    [RelayCommand]
    private async Task ViewBackupContents()
    {
        if (SelectedBackup is null)
        {
            return;
        }

        try
        {
            var viewModel = new BackupDetailsViewModel(
                _archiveInspector,
                _loc,
                _dialogs,
                _loggerFactory.CreateLogger<BackupDetailsViewModel>());
            await viewModel.ShowContentsAsync(SelectedBackup);
            _dialogs.ShowBackupDetails(viewModel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось прочитать содержимое бэкапа");
            _dialogs.ShowError(_loc.Format("BackupReadError", ex.Message));
        }
    }

    [RelayCommand]
    private void CompareBackups()
    {
        if (SelectedBackup is null || Backups.Count < 2)
        {
            return;
        }

        var viewModel = new BackupDetailsViewModel(
            _archiveInspector,
            _loc,
            _dialogs,
            _loggerFactory.CreateLogger<BackupDetailsViewModel>());
        viewModel.PrepareComparison(Backups.ToList(), SelectedBackup);
        _dialogs.ShowBackupDetails(viewModel);
    }

    [RelayCommand]
    private async Task RestoreBackupAsync()
    {
        if (SelectedGame is null || SelectedBackup is null)
        {
            return;
        }

        var entry = SelectedBackup;
        var game = SelectedGame;
        var replace = ReplaceFolder;
        ReplaceFolder = false;
        if (replace && !_dialogs.Confirm(_loc.Format("FullWarning", game.SaveFolder))) return;
        var when = entry.CreatedUtc.ToLocalTime().ToString("g");

        // Если игра запущена — предупреждаем, но не запрещаем восстановление.
        if (IsGameRunning)
        {
            if (!_dialogs.Confirm(_loc.Format("RestoreGameRunning", RunningGameName)))
            {
                return;
            }
        }
        else
        {
            if (!_dialogs.Confirm(_loc.Format("RestoreConfirm", when)))
            {
                return;
            }
        }

        IsBusy = true;
        IsActive = true;
        StatusText = _loc["Restoring"];
        UpdateCommandStates();

        try
        {
            var result = await Task.Run(
                () => _restoreService.Restore(game, entry, true, replace));
            if (result.SafetyBackupFailed)
            {
                if (!_dialogs.Confirm(_loc.Format("UnsafeRestore", result.Message)))
                {
                    StatusText = _loc["Ready"];
                    return;
                }
                result = await Task.Run(() => _restoreService.Restore(game, entry, false, replace));
            }

            if (result.Success)
            {
                StatusText = result.Message;
                LastActionText = _loc.Format("RestoredFrom", when, result.RestoredFileCount);
                RefreshHistory();

                _notifications.Notify(
                    NotificationCategory.Restore,
                    _loc["RestoreNotificationTitle"],
                    _loc.Format("RestoreNotification", when, result.RestoredFileCount));

                if (result.PreRestoreBackup is not null)
                {
                    _dialogs.ShowInfo(_loc.Format("RestoreSafetyInfo", result.Message));
                }
                else
                {
                    _dialogs.ShowInfo(result.Message);
                }
            }
            else
            {
                StatusText = _loc["RestoreFailed"];
                LastActionText = _loc["RestoreError"];

                // Если файлы заняты — скорее всего виновата запущенная игра.
                if (result.LikelyFileLocked)
                {
                    _dialogs.ShowError(_loc["RestoreLocked"]);
                    _notifications.Notify(
                        NotificationCategory.Error,
                        _loc["RestoreErrorTitle"],
                        _loc["RestoreLockedShort"],
                        force: true);
                }
                else
                {
                    _dialogs.ShowError(result.Message);
                    _notifications.Notify(
                        NotificationCategory.Error,
                        _loc["RestoreErrorTitle"],
                        result.Message,
                        force: true);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка восстановления");
            _dialogs.ShowError(_loc.Format("RestoreErrorDialog", ex.Message));
            StatusText = _loc["RestoreError"];
            LastActionText = _loc["RestoreError"];
            _notifications.Notify(
                NotificationCategory.Error,
                _loc["RestoreErrorNotifyTitle"],
                ex.Message,
                force: true);
        }
        finally
        {
            IsBusy = false;
            IsActive = false;
            UpdateCommandStates();
        }
    }

    private int _historyRequest;

    [RelayCommand]
    private void RefreshHistory() => _ = LoadHistoryAsync();

    private async Task LoadHistoryAsync()
    {
        Backups.Clear();
        if (SelectedGame is null)
        {
            OnPropertyChanged(nameof(BackupsSummary));
            OnPropertyChanged(nameof(CanCompareBackups));
            return;
        }

        var game = SelectedGame;
        var request = ++_historyRequest;
        IReadOnlyList<BackupEntry> entries;
        try
        {
            entries = await Task.Run(() => _historyService.GetHistory(game));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "History read failed");
            return;
        }

        if (request != _historyRequest || game != SelectedGame) return;
        foreach (var entry in entries)
        {
            Backups.Add(entry);
        }

        OnPropertyChanged(nameof(BackupsSummary));
    }

    partial void OnSelectedGameChanged(GameProfile? value)
    {
        OnPropertyChanged(nameof(HasSelectedGame));
        OnPropertyChanged(nameof(CanReplaceFolder));
        OnPropertyChanged(nameof(SelectedGameName));
        LaunchGameCommand.NotifyCanExecuteChanged();
        StopGameCommand.NotifyCanExecuteChanged();
        CreateBackupCommand.NotifyCanExecuteChanged();
        CreateQuickBackupCommand.NotifyCanExecuteChanged();
        RefreshHistory();
    }

    [RelayCommand]
    private void OpenBackupFolder()
    {
        if (SelectedBackup is null)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{SelectedBackup.ArchivePath}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось открыть папку бэкапа {File}", SelectedBackup.ArchivePath);
            _dialogs.ShowError(_loc.Format("OpenBackupFolderError", ex.Message));
        }
    }

    partial void OnSelectedBackupChanged(BackupEntry? value)
    {
        ReplaceFolder = false;
        OnPropertyChanged(nameof(HasSelectedBackup));
        OnPropertyChanged(nameof(CanCompareBackups));
    }

    partial void OnIsGameRunningChanged(bool value)
    {
        LaunchGameCommand.NotifyCanExecuteChanged();
        StopGameCommand.NotifyCanExecuteChanged();
    }

    partial void OnWatchModeEnabledChanged(bool value)
    {
        _settings.WatchModeEnabled = value;
        RefreshWatcher();
        SaveSettings();
    }

    private bool CanRunBackup() => SelectedGame is not null && !IsBusy;

    private async Task RunBackupAsync(
        Func<BackupEntry> action,
        string successMessageKey,
        NotificationCategory? successCategory = null)
    {
        IsBusy = true;
        IsActive = true;
        StatusText = _loc["CreatingBackupStatus"];
        UpdateCommandStates();

        try
        {
            // Архивирование выполняем в фоне, чтобы не подвешивать интерфейс.
            var entry = await Task.Run(action);

            RefreshHistory();
            SelectedBackup = Backups.FirstOrDefault(b => b.ArchivePath == entry.ArchivePath);

            var successMessage = _loc[successMessageKey];
            StatusText = $"{successMessage}: {Path.GetFileName(entry.ArchivePath)} ({FormatSize(entry.SizeBytes)})";
            LastActionText = $"{successMessage} {DateTime.Now:HH:mm:ss} · {FormatSize(entry.SizeBytes)}";

            if (successCategory is { } category)
            {
                var gameName = _runningGame?.Name ?? SelectedGame?.Name ?? _loc["NotificationTitle"];
                _notifications.Notify(
                    category,
                    _loc["QuickBackupNotifyTitle"],
                    $"{gameName}: {DateTime.Now:HH:mm:ss} · {FormatSize(entry.SizeBytes)}");
            }
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Бэкап не создан");
            _dialogs.ShowError(ex.Message);
            StatusText = _loc["BackupNotCreated"];
            LastActionText = _loc["BackupNotCreated"];
            _notifications.Notify(
                NotificationCategory.Error, _loc["BackupNotCreatedTitle"], ex.Message, force: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка создания бэкапа");
            _dialogs.ShowError(_loc.Format("BackupErrorDialog", ex.Message));
            StatusText = _loc["BackupError"];
            LastActionText = _loc["BackupError"];
            _notifications.Notify(
                NotificationCategory.Error, _loc["BackupErrorTitle"], ex.Message, force: true);
        }
        finally
        {
            IsBusy = false;
            IsActive = false;
            UpdateCommandStates();
        }
    }

    private void OnGameStarted(object? sender, GameProfile game)
    {
        RunOnUi(() =>
        {
            _runningGame = game;
            IsGameRunning = true;
            RunningGameName = game.Name;
            StatusText = _loc.Format("GameStartedStatus", game.Name);
            LastActionText = _loc.Format("GameStartedLast", game.Name);

            // Не перезапускаем планировщик, если он уже следит за этой же игрой
            // (например, сработали и лаунчер, и наблюдатель).
            if (game.Enabled && _scheduler.CurrentGame?.Id != game.Id)
            {
                _scheduler.Start(game);
            }

            _notifications.Notify(
                NotificationCategory.GameLifecycle,
                _loc["NotificationTitle"],
                _loc.Format("GameStartedNotify", game.Name));
        });
    }

    private void OnGameStopped(object? sender, GameProfile game)
    {
        RunOnUi(() =>
        {
            _scheduler.Stop();
            _runningGame = null;
            IsGameRunning = false;
            RunningGameName = string.Empty;
            StatusText = _loc.Format("GameStoppedStatus", game.Name);
            LastActionText = _loc.Format("GameStoppedLast", game.Name);
            RefreshHistory();

            _notifications.Notify(
                NotificationCategory.GameLifecycle,
                _loc["NotificationTitle"],
                _loc.Format("GameStoppedNotify", game.Name));
        });

        if (!game.Enabled)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                BackupEntry? entry;
                for (var attempt = 0; ; attempt++)
                {
                    try
                    {
                        entry = _backupService.CreateIfChanged(game);
                        break;
                    }
                    catch (Exception ex) when (attempt < 3 &&
                        ex is IOException or UnauthorizedAccessException or BackupValidationException)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(5));
                    }
                }

                if (entry is null) return;
                RunOnUi(() =>
                {
                    StatusText = _loc["FinalBackupCreated"];
                    LastActionText = _loc.Format(
                        "FinalBackupLast",
                        DateTime.Now.ToString("HH:mm:ss"),
                        FormatSize(entry.SizeBytes));
                    RefreshHistory();
                });
            }
            catch (BackupValidationException ex)
            {
                _logger.LogWarning(ex, "Финальный бэкап отклонён для {Game}", game.Name);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogDebug(ex, "Финальный бэкап пропущен для {Game}", game.Name);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Не удалось создать финальный бэкап для {Game}", game.Name);
            }
        });
    }

    private void OnBackupCreated(object? sender, BackupEntry entry)
    {
        RunOnUi(() =>
        {
            LastActionText = _loc.Format("AutoBackupLast", entry.CreatedUtc.ToLocalTime().ToString("HH:mm:ss"), FormatSize(entry.SizeBytes));
            StatusText = _loc["AutoBackupStatus"];
            RefreshHistory();

            var gameName = _runningGame?.Name ?? _loc["NotificationTitle"];
            var time = entry.CreatedUtc.ToLocalTime().ToString("HH:mm:ss");
            _notifications.Notify(
                NotificationCategory.AutoBackup,
                _loc["AutoBackupNotifyTitle"],
                $"{gameName}: {time} · {FormatSize(entry.SizeBytes)}");
        });
    }

    private void OnBackupSkipped(object? sender, GameProfile game)
    {
        RunOnUi(() =>
        {
            LastActionText = _loc.Format("BackupSkippedLast", DateTime.Now.ToString("HH:mm:ss"));
        });
    }

    private void OnBackupRejected(object? sender, string message)
    {
        RunOnUi(() =>
        {
            StatusText = _loc["BackupRejectedStatus"];
            LastActionText = _loc.Format("BackupRejectedLast", DateTime.Now.ToString("HH:mm:ss"));

            _notifications.Notify(
                NotificationCategory.Error,
                _loc["BackupRejectedTitle"],
                message,
                force: true);
        });
    }

    private void RefreshWatcher() =>
        _processWatcher.Configure(_settings.Games, _settings.WatchModeEnabled);

    private void UpdateCommandStates()
    {
        CreateBackupCommand.NotifyCanExecuteChanged();
        CreateQuickBackupCommand.NotifyCanExecuteChanged();
    }

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.Invoke(action);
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

    private bool SaveSettings()
    {
        try
        {
            _configStore.Save(_settings);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Не удалось сохранить настройки");
            _dialogs.ShowError(_loc.Format("SaveErrorDialog", ex.Message));
            return false;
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
