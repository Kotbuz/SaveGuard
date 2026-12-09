namespace SaveGuard.Core.Models;

/// <summary>Файл, записанный внутри ZIP-архива бэкапа.</summary>
public sealed class BackupArchiveFile
{
    public string RelativePath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public DateTime LastWriteUtc { get; init; }
}
