namespace SaveGuard.Core.Models;

public enum BackupFileChangeType
{
    Unchanged,
    Added,
    Removed,
    SizeChanged,
}

/// <summary>Результат сравнения одного пути между двумя архивами.</summary>
public sealed class BackupFileChange
{
    public string RelativePath { get; init; } = string.Empty;

    public BackupFileChangeType ChangeType { get; init; }

    public long? PreviousSizeBytes { get; init; }

    public long? CurrentSizeBytes { get; init; }
}
