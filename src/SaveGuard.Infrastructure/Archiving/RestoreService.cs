using SaveGuard.Core;
using System.IO.Compression;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>
/// Восстанавливает сохранения игры из архива. Перед подменой создаёт страховочный
/// бэкап текущего состояния, затем распаковывает архив во временную папку и
/// переносит файлы на место (перезаписывая совпадающие).
/// </summary>
public sealed class RestoreService : IRestoreService
{
    private readonly IBackupService _backupService;
    private readonly ILogger<RestoreService> _logger;

    public RestoreService(IBackupService backupService, ILogger<RestoreService> logger)
    {
        _backupService = backupService;
        _logger = logger;
    }

    public RestoreResult Restore(GameProfile game, BackupEntry entry, bool createSafetyBackup = true, bool replaceFolder = false)
    {
        lock (BackupService.ArchiveGate) return RestoreCore(game, entry, createSafetyBackup, replaceFolder);
    }

    private RestoreResult RestoreCore(GameProfile game, BackupEntry entry, bool createSafetyBackup, bool replaceFolder)
    {
        if (!File.Exists(entry.ArchivePath))
        {
            return new RestoreResult
            {
                Success = false,
                Message = $"Файл бэкапа не найден: {entry.ArchivePath}",
            };
        }

        if (string.IsNullOrWhiteSpace(game.SaveFolder))
        {
            return new RestoreResult
            {
                Success = false,
                Message = "Не задана папка сохранений игры.",
            };
        }

        BackupEntry? safetyBackup = null;

        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game.SaveFolder));
            if (Directory.GetParent(root) is null ||
                (replaceFolder && (game.SelectionMode != SaveSelectionMode.WholeFolder ||
                    Path.GetFullPath(entry.ArchivePath).StartsWith(root + Path.DirectorySeparatorChar,
                        PathRules.Comparison))))
                throw new InvalidOperationException(root);

            EnsureNoLinks(root);
            var tempDir = Path.Combine(Path.GetDirectoryName(root)!, ".sg-stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var copied = ExtractToTemp(entry.ArchivePath, tempDir);
                if (copied == 0) throw new InvalidDataException("Пустой архив.");
                if (createSafetyBackup && Directory.Exists(root))
                {
                    try
                    {
                        var targets = Directory.EnumerateFiles(tempDir, "*", SearchOption.AllDirectories)
                            .Select(file => Path.Combine(root, Path.GetRelativePath(tempDir, file))).ToArray();
                        foreach (var target in targets) EnsureNoLinks(Path.GetDirectoryName(target)!);
                        safetyBackup = _backupService.CreateSafetyBackup(game, targets);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Safety backup failed");
                        return new RestoreResult { SafetyBackupFailed = true, Message = ex.Message };
                    }
                }

                if (replaceFolder)
                    ReplaceFolder(tempDir, root);
                else
                    CopyIntoPlace(tempDir, root);

                _logger.LogInformation(
                    "Восстановление завершено для {Game}: {Count} файлов",
                    game.Name, copied);

                return new RestoreResult
                {
                    Success = true,
                    RestoredFileCount = copied,
                    PreRestoreBackup = safetyBackup,
                    Message = copied == 0
                        ? "Архив пуст — ничего не восстановлено."
                        : $"Восстановлено файлов: {copied}.",
                };
            }
            finally
            {
                TryDeleteDirectory(tempDir);
            }
        }
        catch (Exception ex)
        {
            var locked = ex is IOException && (ex.HResult & 0xffff) is 32 or 33;

            _logger.LogError(ex, "Ошибка восстановления для {Game}", game.Name);
            return new RestoreResult
            {
                Success = false,
                PreRestoreBackup = safetyBackup,
                LikelyFileLocked = locked,
                Message = locked
                    ? "Не удалось восстановить сохранения: файлы заняты (вероятно, запущена игра)."
                    : $"Не удалось восстановить сохранения: {ex.Message}",
            };
        }
    }

    private static int ExtractToTemp(string archivePath, string tempDir)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        CheckLimits(archive);
        var drive = Path.GetPathRoot(tempDir);
        if (drive is { Length: 3 } && new DriveInfo(drive).AvailableFreeSpace < archive.Entries.Sum(e => e.Length))
            throw new InvalidOperationException("Недостаточно места для распаковки архива.");
        var count = 0;

        foreach (var entry in archive.Entries)
        {
            // Пропускаем каталоги (в ZIP имена каталогов оканчиваются на '/').
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            // Защита от path traversal: нормализуем и проверяем, что путь внутри tempDir.
            var destinationPath = Path.GetFullPath(Path.Combine(tempDir, entry.FullName));
            if ((OperatingSystem.IsWindows() && entry.FullName.Contains(':')) || !destinationPath.StartsWith(Path.GetFullPath(tempDir) + Path.DirectorySeparatorChar, PathRules.Comparison))
            {
                throw new InvalidOperationException(
                    $"Архив содержит недопустимый путь: {entry.FullName}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            entry.ExtractToFile(destinationPath, overwrite: false);
            count++;
        }

        return count;
    }

    internal static void CheckLimits(ZipArchive archive)
    {
        if (archive.Entries.Count > 250_000 || archive.Entries.Sum(e => e.Length) > 64L * 1024 * 1024 * 1024)
            throw new InvalidDataException("Превышен допустимый размер архива.");
    }

    private static void EnsureNoLinks(string path)
    {
        for (var item = new DirectoryInfo(path); item != null; item = item.Parent)
        {
            if (item.Exists && item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException(item.FullName);
        }
    }

    private static void ReplaceFolder(string stage, string root)
    {
        var old = stage + ".original";
        var existed = Directory.Exists(root);
        if (existed) Directory.Move(root, old);
        try
        {
            Directory.Move(stage, root);
        }
        catch
        {
            if (existed) Directory.Move(old, root);
            throw;
        }

        if (existed) TryDeleteDirectory(old);
    }

    private static void CopyIntoPlace(string stage, string root)
    {
        var undo = new Stack<(string Target, string? Original)>();
        var rollback = stage + ".rollback";
        Directory.CreateDirectory(rollback);
        try
        {
            foreach (var file in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var target = Path.Combine(root, Path.GetRelativePath(stage, file));
                var parent = Path.GetDirectoryName(target)!;
                EnsureNoLinks(parent);
                Directory.CreateDirectory(parent);
                if (File.Exists(target))
                {
                    var original = Path.Combine(rollback, Guid.NewGuid().ToString("N"));
                    File.Replace(file, target, original);
                    undo.Push((target, original));
                }
                else
                {
                    File.Move(file, target);
                    undo.Push((target, null));
                }
            }
        }
        catch (Exception failure)
        {
            var errors = new List<Exception>();
            foreach (var (target, original) in undo)
            {
                try
                {
                    if (original == null) File.Delete(target);
                    else File.Move(original, target, overwrite: true);
                }
                catch (Exception ex) { errors.Add(ex); }
            }

            if (errors.Count > 0)
                throw new AggregateException($"Не удалось завершить откат. Файлы: {rollback}", errors.Prepend(failure));
            TryDeleteDirectory(rollback);
            throw;
        }

        TryDeleteDirectory(rollback);
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception)
        {
            // Временная папка может остаться — не критично.
        }
    }
}
