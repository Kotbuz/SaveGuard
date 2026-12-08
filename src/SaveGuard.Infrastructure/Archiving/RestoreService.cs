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

    public RestoreResult Restore(GameProfile game, BackupEntry entry, bool createSafetyBackup = true)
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
            // 1. Страховочный бэкап текущего состояния (чтобы можно было откатиться).
            if (createSafetyBackup && Directory.Exists(game.SaveFolder))
            {
                try
                {
                    safetyBackup = _backupService.CreateBackup(game, BackupReason.PreRestore);
                    _logger.LogInformation(
                        "Создан страховочный бэкап перед восстановлением: {File}",
                        Path.GetFileName(safetyBackup.ArchivePath));
                }
                catch (InvalidOperationException)
                {
                    // Нет файлов для страховки — продолжаем без него.
                    _logger.LogWarning("Страховочный бэкап не создан: нет файлов сохранений.");
                }
            }

            // 2. Распаковываем архив во временную папку.
            var tempDir = Path.Combine(
                Path.GetTempPath(), "SaveGuardRestore", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                var restored = ExtractToTemp(entry.ArchivePath, tempDir);

                // 3. Переносим файлы на место, перезаписывая существующие.
                Directory.CreateDirectory(game.SaveFolder);
                var copied = CopyIntoPlace(tempDir, game.SaveFolder);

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
            var locked = ex is IOException or UnauthorizedAccessException;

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
            if (!destinationPath.StartsWith(Path.GetFullPath(tempDir), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Архив содержит недопустимый путь: {entry.FullName}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            entry.ExtractToFile(destinationPath, overwrite: true);
            count++;
        }

        return count;
    }

    private static int CopyIntoPlace(string tempDir, string saveFolder)
    {
        var files = Directory.EnumerateFiles(tempDir, "*", SearchOption.AllDirectories);
        var copied = 0;

        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(tempDir, file);
            var destination = Path.Combine(saveFolder, relative);

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

            // Копируем во временный файл рядом и атомарно заменяем целевой.
            var tempDestination = destination + ".sgtmp";
            File.Copy(file, tempDestination, overwrite: true);
            File.Move(tempDestination, destination, overwrite: true);
            copied++;
        }

        return copied;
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
