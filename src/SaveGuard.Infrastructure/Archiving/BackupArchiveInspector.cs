using System.IO.Compression;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>Читает состав ZIP-архивов и сравнивает пути и размеры файлов.</summary>
public sealed class BackupArchiveInspector : IBackupArchiveInspector
{
    public IReadOnlyList<BackupArchiveFile> GetFiles(BackupEntry backup)
    {
        using var archive = ZipFile.OpenRead(backup.ArchivePath);
        return archive.Entries
            .Where(entry => !string.IsNullOrEmpty(entry.Name))
            .Select(entry => new BackupArchiveFile
            {
                RelativePath = entry.FullName.Replace(Path.DirectorySeparatorChar, '/'),
                SizeBytes = entry.Length,
                LastWriteUtc = entry.LastWriteTime.UtcDateTime,
            })
            .OrderBy(file => file.RelativePath, Core.PathRules.Comparer)
            .ToList();
    }

    public IReadOnlyList<BackupFileChange> Compare(BackupEntry previous, BackupEntry current) =>
        Core.ArchiveComparison.Compare(GetFiles(previous), GetFiles(current));
}
