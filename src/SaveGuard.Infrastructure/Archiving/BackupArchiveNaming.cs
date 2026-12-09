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
    private const string LegacyTimestampFormat = "yyyy-MM-dd_HH-mm-ss";

    /// <summary>Формирует имя обычного архива для указанного времени и причины.</summary>
    public static string BuildArchiveFileName(DateTime createdUtc, BackupReason reason)
    {
        var utc = DateTime.SpecifyKind(createdUtc, DateTimeKind.Utc);
        var local = new DateTimeOffset(utc).ToLocalTime();
        var offset = local.Offset;
        var sign = offset < TimeSpan.Zero ? '-' : '+';
        var absoluteOffset = offset.Duration();
        var offsetText = $"{sign}{(int)absoluteOffset.TotalHours:00}{absoluteOffset.Minutes:00}";
        var stamp = $"{local.ToString(TimestampFormat, CultureInfo.InvariantCulture)}_{offsetText}";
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

        var offsetSeparator = timestampPart.LastIndexOf('_');
        var offsetPart = offsetSeparator < 0 ? string.Empty : timestampPart[(offsetSeparator + 1)..];
        if (TryParseOffset(offsetPart, out var offset) &&
            DateTime.TryParseExact(
                timestampPart[..offsetSeparator],
                TimestampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localTimestamp))
        {
            try
            {
                createdUtc = new DateTimeOffset(localTimestamp, offset).UtcDateTime;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
        else if (DateTime.TryParseExact(
                     timestampPart,
                     LegacyTimestampFormat,
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                     out var legacyUtc))
        {
            createdUtc = legacyUtc;
        }
        else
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

    private static bool TryParseOffset(string value, out TimeSpan offset)
    {
        offset = default;
        if (value.Length != 5 || (value[0] != '+' && value[0] != '-') ||
            !int.TryParse(value.AsSpan(1, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var hours) ||
            !int.TryParse(value.AsSpan(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) ||
            hours > 14 || minutes > 59 || (hours == 14 && minutes != 0))
        {
            return false;
        }

        var total = new TimeSpan(hours, minutes, 0);
        offset = value[0] == '-' ? -total : total;
        return true;
    }
}
