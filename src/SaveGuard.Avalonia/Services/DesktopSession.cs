using Microsoft.Extensions.DependencyInjection;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure;
using SaveGuard.Infrastructure.Archiving;
using SaveGuard.Infrastructure.Config;
using SaveGuard.Platform.Windows;

namespace SaveGuard.Desktop.Services;

internal sealed class DesktopSession : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly ProfileStore _store;
    private readonly IProcessWatcher _watcher;
    private readonly IBackupScheduler _scheduler;
    private readonly object _sync = new();
    private readonly CancellationTokenSource _closing = new();
    private GameProfile? _running;
    private bool _disposed;

    public AppSettings Settings => _store.Settings;
    public IBackupService Backups { get; }
    public IBackupHistoryService History { get; }
    public IBackupTransferService Transfer { get; }
    public IBackupArchiveInspector Inspector { get; }
    public IRestoreService Restore { get; }
    public ISteamLibraryScanner Steam { get; }
    public IExecutableFinder Executables { get; }
    public ISaveFolderScanner Saves { get; }
    public IGameLauncher Launcher { get; }
    public GameProfile? Running { get { lock (_sync) return _running; } }
    public event Action? RunningChanged;
    public event Action<BackupEntry>? Created;
    public event Action<string>? Error;

    public DesktopSession(AppPaths paths)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows x64");
        // The installed WPF client only uses the default profile. Isolated test profiles have their own lease.
        var shared = string.Equals(Path.GetFullPath(paths.RootFolder), new AppPaths().RootFolder,
            StringComparison.OrdinalIgnoreCase);
        _store = new ProfileStore(paths, watchLegacy: shared);
        try
        {
            var services = new ServiceCollection();
            services.AddLogging().AddInfrastructure().AddWindowsServices();
            services.AddSingleton<IAppPaths>(paths);
            _services = services.BuildServiceProvider();
            Backups = _services.GetRequiredService<IBackupService>();
            Backups.Compression = Settings.Compression;
            History = _services.GetRequiredService<IBackupHistoryService>();
            Transfer = _services.GetRequiredService<IBackupTransferService>();
            Restore = _services.GetRequiredService<IRestoreService>();
            Inspector = _services.GetRequiredService<IBackupArchiveInspector>();
            Steam = _services.GetRequiredService<ISteamLibraryScanner>();
            Executables = _services.GetRequiredService<IExecutableFinder>();
            Saves = _services.GetRequiredService<ISaveFolderScanner>();
            Launcher = _services.GetRequiredService<IGameLauncher>();
            _watcher = _services.GetRequiredService<IProcessWatcher>();
            _scheduler = _services.GetRequiredService<IBackupScheduler>();
            Launcher.GameStarted += Started;
            Launcher.GameStopped += Stopped;
            _watcher.GameProcessDetected += Started;
            _watcher.GameProcessExited += Stopped;
            _scheduler.BackupCreated += (_, entry) => Created?.Invoke(entry);
            _scheduler.BackupRejected += (_, message) => Error?.Invoke(message);
        }
        catch
        {
            _services?.Dispose();
            _store.Dispose();
            throw;
        }
    }

    public void Verify() => _store.Verify();

    public void Watch() => _watcher.Configure(Settings.Games.Where(game => game.Enabled), Settings.WatchModeEnabled);

    public void Suspend()
    {
        _watcher.Configure([], false);
        _scheduler.Stop();
        _closing.Cancel();
    }

    private void CheckFolders(GameProfile game, string archiveRoot)
    {
        if (string.IsNullOrWhiteSpace(game.SaveFolder) || !Path.IsPathFullyQualified(game.SaveFolder))
            throw new InvalidDataException(Strings.Get("ErrSaveFolderRequired"));
        string saves = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game.SaveFolder)) + Path.DirectorySeparatorChar;
        string archives = Path.TrimEndingDirectorySeparator(Path.GetFullPath(archiveRoot)) + Path.DirectorySeparatorChar;
        string data = Path.TrimEndingDirectorySeparator(_store.Paths.RootFolder) + Path.DirectorySeparatorChar;
        if (Directory.GetParent(Path.GetFullPath(game.SaveFolder)) == null ||
            saves.StartsWith(archives, StringComparison.OrdinalIgnoreCase) ||
            archives.StartsWith(saves, StringComparison.OrdinalIgnoreCase) ||
            data.StartsWith(saves, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Strings.Get("PathConflict"));
    }

    public RestoreResult RestoreGame(GameProfile game, BackupEntry entry, bool safety, bool full)
    {
        Verify();
        CheckFolders(game, Settings.BackupRootFolder);
        if (game.Id != entry.GameProfileId) throw new InvalidDataException(entry.ArchivePath);
        return Restore.Restore(game, entry, safety, full);
    }

    public BackupEntry Create(GameProfile game, bool quick)
    {
        Verify();
        CheckFolders(game, Settings.BackupRootFolder);
        return quick ? Backups.CreateQuickBackup(game) : Backups.CreateBackup(game, BackupReason.Manual);
    }

    public void Export(string path)
    {
        Verify();
        var target = Path.GetFullPath(path);
        if (!string.Equals(Path.GetExtension(target), ".zip", StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith(Path.TrimEndingDirectorySeparator(Settings.BackupRootFolder) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Strings.Get("ExportLocation"));
        Transfer.Export(target, Settings.Games);
    }

    public void Import(string path, List<GameProfile> games, Dictionary<Guid, Guid> map)
    {
        if (Running != null) throw new InvalidOperationException(Strings.Get("AlreadyRunning"));
        foreach (var game in games.Where(g => map.ContainsValue(g.Id))) CheckFolders(game, Settings.BackupRootFolder);
        _store.Import(path, Settings.WithGames(games), map);
        Watch();
    }

    public void SavePlacement(WindowPlacement placement)
    {
        var next = Settings.WithGames(Settings.Games);
        next.MainWindow = placement;
        _store.Save(next);
    }

    public void Save(AppSettings next)
    {
        foreach (var game in next.Games) CheckFolders(game, next.BackupRootFolder);
        if (next.StartWithWindows != Settings.StartWithWindows)
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            Platform.Windows.Startup.StartupService.Apply(next.StartWithWindows, () => _store.Save(next));
        }
        else _store.Save(next);
        Backups.Compression = next.Compression;
        if (!next.WatchModeEnabled && Running is { } current && Launcher.RunningGame == null)
        {
            lock (_sync)
            {
                if (_running == current && Launcher.RunningGame == null)
                {
                    _scheduler.Stop();
                    _running = null;
                }
            }
        }
        Watch();
    }

    private void Started(object? sender, GameProfile game)
    {
        lock (_sync)
        {
            if (_disposed || _closing.IsCancellationRequested || _running != null) return;
            if (sender == _watcher && !Settings.WatchModeEnabled) return;
            _running = game;
            if (game.Enabled)
            {
                try
                {
                    CheckFolders(game, Settings.BackupRootFolder);
                    _scheduler.Start(game);
                }
                catch (Exception ex) { Error?.Invoke(ex.Message); }
            }
        }
        RunningChanged?.Invoke();
    }

    private void Stopped(object? sender, GameProfile game)
    {
        lock (_sync)
        {
            if (_disposed || _running?.Id != game.Id) return;
            if (sender == _watcher && Launcher.RunningGame?.Id == game.Id) return;
            var active = _scheduler.IsActive;
            _scheduler.Stop();
            _running = null;
            if (active) _ = FinalBackupAsync(game, _closing.Token);
        }
        RunningChanged?.Invoke();
    }

    private async Task FinalBackupAsync(GameProfile game, CancellationToken token)
    {
        try
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    var entry = await Task.Run(() => Backups.CreateIfChanged(game), token);
                    if (entry != null) Created?.Invoke(entry);
                    return;
                }
                catch (Exception ex) when (attempt < 3 &&
                    ex is IOException or UnauthorizedAccessException or Core.BackupValidationException)
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), token);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Error?.Invoke(ex.Message); }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _closing.Cancel();
            _scheduler.Stop();
        }
        _services.Dispose();
        lock (BackupService.ArchiveGate) _store.Dispose();
        _closing.Dispose();
    }
}
