using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>
/// Читает историю бэкапов игры прямо из папки архивов (файл-ориентированный подход,
/// без отдельного индекса).
/// </summary>
public sealed class BackupHistoryService : IBackupHistoryService
{
    private readonly IAppPaths _paths;
    private readonly ILogger<BackupHistoryService> _logger;

    public BackupHistoryService(IAppPaths paths, ILogger<BackupHistoryService> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public IReadOnlyList<BackupEntry> GetHistory(GameProfile game)
    {
        var gameFolder = _paths.GetGameBackupsFolder(game.Id);
        if (!Directory.Exists(gameFolder))
        {
            return Array.Empty<BackupEntry>();
        }

        var entries = new List<BackupEntry>();

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(gameFolder, "*.zip");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось прочитать историю бэкапов игры {Game}", game.Name);
            return Array.Empty<BackupEntry>();
        }

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);

            if (BackupArchiveNaming.IsQuickArchive(fileName))
            {
                entries.Add(new BackupEntry
                {
                    GameProfileId = game.Id,
                    ArchivePath = file,
                    CreatedUtc = File.GetLastWriteTimeUtc(file),
                    SizeBytes = new FileInfo(file).Length,
                    Reason = BackupReason.Quick,
                    IsQuick = true,
                });
                continue;
            }

            if (!BackupArchiveNaming.TryParseArchiveFileName(fileName, out var createdUtc, out var reason))
            {
                continue;
            }

            entries.Add(new BackupEntry
            {
                GameProfileId = game.Id,
                ArchivePath = file,
                CreatedUtc = createdUtc,
                SizeBytes = new FileInfo(file).Length,
                Reason = reason,
                IsQuick = false,
            });
        }

        return entries
            .OrderByDescending(e => e.CreatedUtc)
            .ToList();
    }

    public void Delete(BackupEntry entry)
    {
        try
        {
            if (File.Exists(entry.ArchivePath))
            {
                File.Delete(entry.ArchivePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось удалить бэкап {File}", entry.ArchivePath);
            throw;
        }
    }
}
