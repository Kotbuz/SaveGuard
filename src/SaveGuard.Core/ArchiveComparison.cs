using SaveGuard.Core.Models;

namespace SaveGuard.Core;

/// <summary>Сравнивает состав архивов по относительным путям и размерам без чтения ZIP.</summary>
public static class ArchiveComparison
{
    public static IReadOnlyList<BackupFileChange> Compare(
        IReadOnlyList<BackupArchiveFile> previous, IReadOnlyList<BackupArchiveFile> current)
    {
        var oldFiles = Index(previous);
        var newFiles = Index(current);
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
