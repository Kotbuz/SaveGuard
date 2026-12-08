namespace SaveGuard.Core.Models;

/// <summary>
/// Информация об одном файле сохранения, участвующем в бэкапе.
/// </summary>
public sealed class SaveFileInfo
{
    /// <summary>Полный путь к файлу.</summary>
    public string FullPath { get; init; } = string.Empty;

    /// <summary>Путь относительно папки сохранений (как будет в архиве).</summary>
    public string RelativePath { get; init; } = string.Empty;

    /// <summary>Размер файла в байтах.</summary>
    public long SizeBytes { get; init; }

    /// <summary>Время последней записи файла (UTC).</summary>
    public DateTime LastWriteUtc { get; init; }
}
