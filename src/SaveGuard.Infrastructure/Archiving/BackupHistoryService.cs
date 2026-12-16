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

    public IReadOnlyList<BackupEntry> GetHistory(GameProfile game, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var directory = new DirectoryInfo(_paths.GetGameBackupsFolder(game.Id));
        var entries = new List<BackupEntry>();
        try
        {
            // Windows supplies size and last-write time in the directory enumeration.
            foreach (var file in directory.EnumerateFiles("*.zip"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var quick = BackupArchiveNaming.IsQuickArchive(file.Name);
                var reason = BackupReason.Quick;
                var created = file.LastWriteTimeUtc;
                if (!quick && !BackupArchiveNaming.TryParseArchiveFileName(file.Name, out created, out reason))
                    continue;

                entries.Add(new BackupEntry
                {
                    GameProfileId = game.Id,
                    ArchivePath = file.FullName,
                    CreatedUtc = created,
                    SizeBytes = file.Length,
                    Reason = reason,
                    IsQuick = quick
                });
            }
        }
        catch (DirectoryNotFoundException)
        {
            // A new game has no archive directory until its first backup.
            return Array.Empty<BackupEntry>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Не удалось прочитать историю бэкапов игры {Game}", game.Name);
            throw;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return entries.OrderByDescending(e => e.CreatedUtc).ToArray();
    }

    public void Delete(BackupEntry entry)
    {
        try
        {
            lock (BackupService.ArchiveGate)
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
