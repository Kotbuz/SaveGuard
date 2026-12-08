namespace SaveGuard.Core.Models;

/// <summary>
/// Запись о созданном архиве резервной копии.
/// </summary>
public sealed class BackupEntry
{
    /// <summary>Уникальный идентификатор записи.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Идентификатор профиля игры, к которому относится бэкап.</summary>
    public Guid GameProfileId { get; set; }

    /// <summary>Время создания бэкапа (UTC).</summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Полный путь к ZIP-архиву.</summary>
    public string ArchivePath { get; set; } = string.Empty;

    /// <summary>Размер архива в байтах.</summary>
    public long SizeBytes { get; set; }

    /// <summary>Причина создания бэкапа.</summary>
    public BackupReason Reason { get; set; }

    /// <summary>
    /// Признак «быстрого» бэкапа: хранится отдельно (quick.zip),
    /// перезаписывается и не участвует в ротации.
    /// </summary>
    public bool IsQuick { get; set; }
}
