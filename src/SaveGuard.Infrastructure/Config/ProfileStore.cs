using SaveGuard.Core;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Config;

/// <summary>Strict opening of a shared 1.1.2 configuration. Never replace unreadable data with defaults.</summary>
public sealed class ProfileStore : IDisposable
{
    private readonly DataDirectoryLease _lease;
    private readonly object _configGate = new();
    private readonly JsonConfigStore _config;
    public AppPaths Paths { get; }
    public AppSettings Settings { get; private set; }

    public ProfileStore(AppPaths paths, bool watchLegacy = true)
    {
        Paths = paths;
        _lease = new DataDirectoryLease(paths, watchLegacy);
        _config = new JsonConfigStore(paths);
        try
        {
            paths.BeforeAccess = _lease.Verify;
            Settings = _config.LoadStrict();
            Validate(Settings);
            var file = paths.ConfigFilePath;
            var backup = Path.Combine(paths.RootFolder, "config.pre-avalonia.json");
            if (File.Exists(file) && !File.Exists(backup))
            {
                var temp = backup + "." + Guid.NewGuid().ToString("N");
                try
                {
                    File.Copy(file, temp);
                    File.Move(temp, backup);
                }
                finally { File.Delete(temp); }
            }

            paths.UseExistingBackupsFolder(Settings.BackupRootFolder);
            Settings.BackupRootFolder = paths.BackupsFolder;
        }
        catch
        {
            _lease.Dispose();
            throw;
        }
    }

    private static void Validate(AppSettings settings)
    {
        if (settings.SchemaVersion != 1 || settings.Games == null ||
            settings.Games.Any(g => g == null || g.Id == Guid.Empty || string.IsNullOrWhiteSpace(g.Name)) ||
            settings.Games.Select(g => g.Id).Distinct().Count() != settings.Games.Count)
            throw new InvalidDataException("Проверьте версию и профили в config.json. Исходный файл сохранён.");
    }

    public void Verify() => _lease.Verify();

    // A window move never needs the archive lock or access to the backup volume.
    public void SavePlacement(WindowPlacement placement)
    {
        lock (_configGate)
        {
            Verify();
            if (Settings.MainWindow == placement) return;
            var next = Settings.WithGames(Settings.Games);
            next.MainWindow = placement;
            _config.WriteConfig(next);
            Settings = next;
        }
    }

    public void Save(AppSettings next)
    {
        lock (Archiving.BackupService.ArchiveGate)
        {
            Verify();
            Validate(next);
            next.BackupRootFolder = Path.TrimEndingDirectorySeparator(next.BackupRootFolder);
            Paths.ChangeBackupLocation(next.BackupRootFolder, () =>
            {
                lock (_configGate)
                {
                    _config.Save(next);
                    Settings = next;
                }
            });
        }
    }

    public void Import(string package, AppSettings next, IReadOnlyDictionary<Guid, Guid> map)
    {
        lock (Archiving.BackupService.ArchiveGate)
        {
            Verify();
            Validate(next);
            if (map.Values.Distinct().Count() != map.Count ||
                !string.Equals(next.BackupRootFolder, Paths.BackupsFolder, PathRules.Comparison))
                throw new InvalidDataException(package);

            // Validate every incoming ZIP on the same volume before touching live archives.
            var stage = new AppPaths(Path.Combine(Paths.BackupsFolder, ".import-" + Guid.NewGuid().ToString("N")));
            stage.EnsureCreated();
            var undo = new Stack<(string Target, string? Original)>();
            var keep = false;
            try
            {
                var transfer = new Archiving.BackupTransferService(stage,
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<Archiving.BackupTransferService>.Instance);
                transfer.ImportBackups(package, map);
                foreach (var id in map.Values)
                {
                    var folder = stage.GetGameBackupsFolder(id);
                    if (!Directory.Exists(folder)) continue;
                    var dest = Directory.CreateDirectory(Paths.GetGameBackupsFolder(id));
                    if (dest.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException(dest.FullName);
                    foreach (var source in Directory.EnumerateFiles(folder, "*.zip"))
                    {
                        var target = Path.Combine(dest.FullName, Path.GetFileName(source));
                        if (File.Exists(target))
                        {
                            var previous = Path.Combine(stage.RootFolder, Guid.NewGuid().ToString("N"));
                            File.Replace(source, target, previous);
                            undo.Push((target, previous));
                        }
                        else
                        {
                            File.Move(source, target);
                            undo.Push((target, null));
                        }
                    }
                }
                Save(next);
            }
            catch
            {
                keep = true;
                foreach (var (target, original) in undo)
                {
                    if (original == null) File.Delete(target);
                    else File.Move(original, target, overwrite: true);
                }
                keep = false;
                throw;
            }
            finally
            {
                if (!keep)
                {
                    try { Directory.Delete(stage.RootFolder, recursive: true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }

    public void Dispose() => _lease.Dispose();
}
