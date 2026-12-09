using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>Читает состав ZIP-бэкапов и сравнивает их содержимое.</summary>
public interface IBackupArchiveInspector
{
    IReadOnlyList<BackupArchiveFile> GetFiles(BackupEntry backup);

    IReadOnlyList<BackupFileChange> Compare(BackupEntry previous, BackupEntry current);
}
