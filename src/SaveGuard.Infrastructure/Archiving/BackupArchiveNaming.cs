using System.Globalization;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>
/// Правила именования и разбора имён архивов бэкапов.
/// Обычный архив: 2026-12-08_18-30-00_auto.zip
/// Быстрый архив: quick.zip
/// </summary>
internal static class BackupArchiveNaming
{
    /// <summary>Имя файла быстрого бэкапа.</summary>
    public const string QuickArchiveFileName = "quick.zip";

    private const string TimestampFormat = "yyyy-MM-dd_HH-mm-ss";

    /// <summary>Формирует имя обычного архива для указанного времени и причины.</summary>
    public static string BuildArchiveFileName(DateTime createdUtc, BackupReason reason)
    {
        var stamp = createdUtc.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        var suffix = reason.ToString().ToLowerInvariant();
        return $"{stamp}_{suffix}.zip";
    }

    /// <summary>
    /// Пытается разобрать имя обычного архива. Возвращает false для quick.zip
    /// и любых файлов, не соответствующих шаблону.
    /// </summary>
    public static bool TryParseArchiveFileName(
        string fileName,
        out DateTime createdUtc,
        out BackupReason reason)
    {
        createdUtc = default;
        reason = default;

        if (string.IsNullOrEmpty(fileName) ||
            fileName.Equals(QuickArchiveFileName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var stem = fileName[..^4]; // убираем ".zip"
        var underscore = stem.LastIndexOf('_');
        if (underscore < 0)
        {
            return false;
        }

        var timestampPart = stem[..underscore];
        var reasonPart = stem[(underscore + 1)..];

        if (!DateTime.TryParseExact(
                timestampPart,
                TimestampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out createdUtc))
        {
            return false;
        }

        if (!Enum.TryParse<BackupReason>(reasonPart, ignoreCase: true, out reason))
        {
            return false;
        }

        return true;
    }

    /// <summary>Проверяет, является ли файл быстрым бэкапом.</summary>
    public static bool IsQuickArchive(string fileName) =>
        fileName.Equals(QuickArchiveFileName, StringComparison.OrdinalIgnoreCase);
}
