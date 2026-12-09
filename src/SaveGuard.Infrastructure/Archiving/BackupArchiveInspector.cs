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
                RelativePath = entry.FullName.Replace('\\', '/'),
                SizeBytes = entry.Length,
                LastWriteUtc = entry.LastWriteTime.UtcDateTime,
            })
            .OrderBy(file => file.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<BackupFileChange> Compare(BackupEntry previous, BackupEntry current)
    {
        var oldFiles = Index(GetFiles(previous));
        var newFiles = Index(GetFiles(current));
        var paths = oldFiles.Keys.Union(newFiles.Keys, StringComparer.OrdinalIgnoreCase);

        return paths
            .Select(path =>
            {
                var hasOld = oldFiles.TryGetValue(path, out var oldFile);
                var hasNew = newFiles.TryGetValue(path, out var newFile);
                var changeType = !hasOld
                    ? BackupFileChangeType.Added
                    : !hasNew
                        ? BackupFileChangeType.Removed
                        : oldFile!.SizeBytes == newFile!.SizeBytes
                            ? BackupFileChangeType.Unchanged
                            : BackupFileChangeType.SizeChanged;

                return new BackupFileChange
                {
                    RelativePath = hasNew ? newFile!.RelativePath : oldFile!.RelativePath,
                    ChangeType = changeType,
                    PreviousSizeBytes = hasOld ? oldFile!.SizeBytes : null,
                    CurrentSizeBytes = hasNew ? newFile!.SizeBytes : null,
                };
            })
            .OrderBy(change => change.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static Dictionary<string, BackupArchiveFile> Index(
        IReadOnlyList<BackupArchiveFile> files)
    {
        var result = new Dictionary<string, BackupArchiveFile>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!result.TryAdd(file.RelativePath, file))
            {
                throw new InvalidDataException(
                    $"Archive contains duplicate file path '{file.RelativePath}'.");
            }
        }

        return result;
    }
}
