using System.IO.Compression;
using Microsoft.Extensions.Logging;
using SaveGuard.Core;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>
/// Движок резервного копирования сохранений: создание ZIP-архивов, ротация и быстрый бэкап.
/// </summary>
public sealed class BackupService : IBackupService
{
    // Минимум прошлых бэкапов, чтобы доверять среднему размеру.
    private const int MinSamplesForValidation = 2;

    private readonly IAppPaths _paths;
    private readonly ILogger<BackupService> _logger;

    public BackupService(IAppPaths paths, ILogger<BackupService> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    internal static readonly object ArchiveGate = new();
    private readonly Dictionary<Guid, (string Signature, string Path)> _lastAutomatic = new();
    public string Compression { private get; set; } = "Optimal";

    public BackupEntry? CreateIfChanged(GameProfile game) => CreateIfChanged(game, null, out _);

    public BackupEntry? CreateIfChanged(GameProfile game, string? baseline, out string signature)
    {
        lock (ArchiveGate)
        {
            var files = SaveFileCollector.CollectFiles(game);
            signature = SaveFileCollector.ComputeSignature(game, files);
            if (signature == baseline) return null;
            if (_lastAutomatic.TryGetValue(game.Id, out var previous) &&
                previous.Signature == signature && File.Exists(previous.Path)) return null;
            var worker = Thread.CurrentThread;
            var priority = worker.Priority;
            try
            {
                worker.Priority = ThreadPriority.BelowNormal;
                return WriteBackup(game, BackupReason.Auto, files, signature);
            }
            finally
            {
                worker.Priority = priority;
            }
        }
    }

    public BackupEntry? CreateSafetyBackup(GameProfile game, IReadOnlyList<string> replacementPaths)
    {
        lock (ArchiveGate)
        {
            var files = SaveFileCollector.CollectFiles(game)
                .Select(path => Path.GetFullPath(path))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var target in replacementPaths)
            {
                try
                {
                    if (File.GetAttributes(target).HasFlag(FileAttributes.ReparsePoint))
                        throw new InvalidDataException(target);
                    files.Add(target);
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }

            return files.Count == 0 ? null : WriteBackup(game, BackupReason.PreRestore, files.ToArray(), null);
        }
    }

    public BackupEntry CreateBackup(GameProfile game, BackupReason reason)
    {
        lock (ArchiveGate)
        {
            var files = SaveFileCollector.CollectFiles(game);
            return WriteBackup(game, reason, files, reason == BackupReason.Auto
                ? SaveFileCollector.ComputeSignature(game, files) : null);
        }
    }

    private BackupEntry WriteBackup(GameProfile game, BackupReason reason, IReadOnlyList<string> files, string? signature)
    {
        var createdUtc = DateTime.UtcNow;
        var fileName = BackupArchiveNaming.BuildArchiveFileName(createdUtc, reason);
        var gameFolder = _paths.GetGameBackupsFolder(game.Id);
        Directory.CreateDirectory(gameFolder);
        var archivePath = Path.Combine(gameFolder, fileName);

        while (File.Exists(archivePath))
        {
            createdUtc = createdUtc.AddSeconds(1);
            archivePath = Path.Combine(gameFolder, BackupArchiveNaming.BuildArchiveFileName(createdUtc, reason));
        }

        var entry = CreateArchive(game, archivePath, createdUtc, reason, false, files);
        if (signature != null) _lastAutomatic[game.Id] = (signature, entry.ArchivePath);

        // Сразу применяем ротацию к обычным бэкапам.
        if (reason != BackupReason.PreRestore) ApplyRetention(game);

        return entry;
    }

    public BackupEntry CreateQuickBackup(GameProfile game)
    {
        lock (ArchiveGate) return WriteQuick(game);
    }

    private BackupEntry WriteQuick(GameProfile game)
    {
        var createdUtc = DateTime.UtcNow;
        var gameFolder = _paths.GetGameBackupsFolder(game.Id);
        Directory.CreateDirectory(gameFolder);
        var archivePath = Path.Combine(gameFolder, BackupArchiveNaming.QuickArchiveFileName);

        return CreateArchive(game, archivePath, createdUtc, BackupReason.Quick, isQuick: true);
    }

    public void ApplyRetention(GameProfile game)
    {
        var gameFolder = _paths.GetGameBackupsFolder(game.Id);
        if (!Directory.Exists(gameFolder))
        {
            return;
        }

        var archives = Directory
            .EnumerateFiles(gameFolder, "*.zip")
            .Where(path => !BackupArchiveNaming.IsQuickArchive(Path.GetFileName(path)))
            .Select(path => new FileInfo(path))
            .OrderByDescending(info => info.LastWriteTimeUtc)
            .ToList();

        var toDelete = new List<FileInfo>();

        // Лимит по возрасту.
        if (game.MaxAgeDays > 0)
        {
            var cutoff = DateTime.UtcNow.AddDays(-game.MaxAgeDays);
            toDelete.AddRange(archives.Where(info => info.LastWriteTimeUtc < cutoff));
        }

        // Лимит по количеству (считаем после удаления по возрасту).
        if (game.MaxBackups > 0)
        {
            var remaining = archives.Except(toDelete).ToList();
            if (remaining.Count > game.MaxBackups)
            {
                toDelete.AddRange(remaining.Skip(game.MaxBackups));
            }
        }

        foreach (var info in toDelete.Distinct())
        {
            try
            {
                info.Delete();
                _logger.LogDebug("Удалён старый бэкап {File}", info.Name);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось удалить старый бэкап {File}", info.Name);
            }
        }
    }

    public IReadOnlyList<SaveFileInfo> GetBackupFilePreview(GameProfile game, CancellationToken token = default) =>
        SaveFileCollector.DescribeFiles(game, token);

    private BackupEntry CreateArchive(
        GameProfile game,
        string archivePath,
        DateTime createdUtc,
        BackupReason reason,
        bool isQuick, IReadOnlyList<string>? files = null)
    {
        files ??= SaveFileCollector.CollectFiles(game);
        if (files.Count == 0)
        {
            throw new InvalidOperationException(
                $"Нет файлов сохранений для игры \"{game.Name}\" (папка: {game.SaveFolder}).");
        }

        // Пишем во временный файл, затем атомарно заменяем целевой архив.
        var tempPath = archivePath + ".tmp";
        if (File.Exists(tempPath))
        {
            File.Delete(tempPath);
        }

        long tempSize;
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                var level = Compression switch
                {
                    "Fastest" => CompressionLevel.Fastest,
                    "NoCompression" => CompressionLevel.NoCompression,
                    _ => CompressionLevel.Optimal,
                };
                foreach (var file in files)
                {
                    AddFileToArchive(archive, game.SaveFolder, file, level);
                }
            }

            ValidateArchive(
                tempPath,
                files.Select(file => GetArchiveEntryName(game.SaveFolder, file)).ToArray());
            tempSize = new FileInfo(tempPath).Length;

            // Проверка адекватности: не создаём явно «битый» бэкап (резко меньше обычного).
            if (!isQuick && game.ValidateBackupSize)
            {
                ValidateSize(game, tempSize);
            }

            File.Move(tempPath, archivePath, overwrite: true);
        }
        catch (Exception)
        {
            TryDelete(tempPath);
            throw;
        }


        var size = new FileInfo(archivePath).Length;
        _logger.LogInformation(
            "Создан бэкап {File} для игры {Game} ({Count} файлов, {Size} байт)",
            Path.GetFileName(archivePath), game.Name, files.Count, size);

        return new BackupEntry
        {
            GameProfileId = game.Id,
            CreatedUtc = createdUtc,
            ArchivePath = archivePath,
            SizeBytes = size,
            Reason = reason,
            IsQuick = isQuick,
        };
    }

    internal static void ValidateArchive(
        string archivePath,
        IReadOnlyCollection<string> expectedEntryNames)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        RestoreService.CheckLimits(archive);
        var actualEntryNames = archive.Entries.Select(entry => entry.FullName).ToArray();
        var actualEntryNameSet = actualEntryNames.ToHashSet(StringComparer.Ordinal);
        var expectedEntryNameSet = expectedEntryNames.ToHashSet(StringComparer.Ordinal);

        if (actualEntryNames.Length != actualEntryNameSet.Count ||
            !actualEntryNameSet.SetEquals(expectedEntryNameSet))
        {
            throw new InvalidDataException("Проверка ZIP не прошла: состав файлов не совпадает с ожидаемым.");
        }

        var buffer = new byte[81920];
        foreach (var entry in archive.Entries)
        {
            using var stream = entry.Open();
            long bytesRead = 0;
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) != 0)
            {
                bytesRead += read;
            }

            if (bytesRead != entry.Length)
            {
                throw new InvalidDataException(
                    $"Проверка ZIP не прошла: файл \"{entry.FullName}\" прочитан не полностью.");
            }
        }
    }

    /// <summary>
    /// Проверяет, что размер нового архива не слишком мал по сравнению с медианой
    /// размеров прошлых бэкапов игры. Бэкап меньше медианы более чем на
    /// <see cref="GameProfile.BackupSizeTolerancePercent"/> процентов считается
    /// некорректным (вероятно, сохранение ещё записывалось или выбран не тот файл).
    /// </summary>
    private void ValidateSize(GameProfile game, long newSize)
    {
        var gameFolder = _paths.GetGameBackupsFolder(game.Id);
        if (!Directory.Exists(gameFolder))
        {
            return;
        }

        var sizes = Directory
            .EnumerateFiles(gameFolder, "*.zip")
            .Where(path => !BackupArchiveNaming.IsQuickArchive(Path.GetFileName(path)))
            .Select(path => new FileInfo(path))
            .Select(info => info.Length)
            .Where(size => size > 0)
            .ToList();

        if (sizes.Count < MinSamplesForValidation)
        {
            // Недостаточно истории — проверять не с чем.
            return;
        }

        sizes.Sort();
        var count = sizes.Count;
        var median = count % 2 == 1
            ? sizes[count / 2]
            : (sizes[(count / 2) - 1] / 2) + (sizes[count / 2] / 2)
              + ((sizes[(count / 2) - 1] % 2 + sizes[count / 2] % 2) / 2);
        var tolerance = Math.Max(0, game.BackupSizeTolerancePercent);
        var threshold = median * (100 - tolerance) / 100;

        if (newSize < threshold)
        {
            var percent = median > 0 ? (int)(100 - (newSize * 100 / median)) : 0;
            _logger.LogWarning(
                "Бэкап игры {Game} отклонён: размер {Size} байт меньше медианы {Median} " +
                "на {Percent}% (порог {Tolerance}%)",
                game.Name, newSize, median, percent, tolerance);

            throw new BackupValidationException(
                $"Бэкап выглядит некорректным: размер {FormatSize(newSize)} " +
                $"намного меньше обычного (медиана {FormatSize(median)}, " +
                $"на {percent}% меньше). Похоже, сохранение ещё записывается или " +
                $"выбран не тот файл. Бэкап не создан.");
        }
    }

    private static string FormatSize(long bytes)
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

    private static void AddFileToArchive(ZipArchive archive, string saveFolder, string filePath, CompressionLevel level)
    {
        var entryName = GetArchiveEntryName(saveFolder, filePath);
        var entry = archive.CreateEntry(entryName, level);

        // Открываем с общим доступом на чтение: игра может держать файл открытым.
        using var source = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var destination = entry.Open();
        source.CopyTo(destination);
    }

    private static string GetArchiveEntryName(string saveFolder, string filePath) =>
        Path.GetRelativePath(saveFolder, filePath).Replace(Path.DirectorySeparatorChar, '/');

    private void TryDelete(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось удалить временный архив {File}", path);
        }
    }
}
