using SaveGuard.Core.Models;
using System.IO.Enumeration;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>
/// Определяет набор файлов сохранений для архивации с учётом папки и опционального фильтра.
/// </summary>
internal static class SaveFileCollector
{
    /// <summary>
    /// Возвращает подробную информацию о файлах, попадающих в бэкап
    /// (с учётом фильтра). Для предпросмотра в интерфейсе.
    /// </summary>
    public static IReadOnlyList<SaveFileInfo> DescribeFiles(GameProfile game)
    {
        var files = CollectFiles(game);
        var result = new List<SaveFileInfo>(files.Count);

        foreach (var file in files)
        {
            try
            {
                var info = new FileInfo(file);
                result.Add(new SaveFileInfo
                {
                    FullPath = file,
                    RelativePath = Path.GetRelativePath(game.SaveFolder, file),
                    SizeBytes = info.Length,
                    LastWriteUtc = info.LastWriteTimeUtc,
                });
            }
            catch (Exception)
            {
                // Файл мог исчезнуть между перечислением и чтением — пропускаем.
            }
        }

        return result
            .OrderByDescending(f => f.LastWriteUtc)
            .ToList();
    }

    /// <summary>
    /// Возвращает список файлов, которые нужно включить в бэкап,
    /// с учётом <see cref="GameProfile.SelectionMode"/>.
    /// </summary>
    public static IReadOnlyList<string> CollectFiles(GameProfile game)
    {
        var saveFolder = game.SaveFolder;

        if (string.IsNullOrWhiteSpace(saveFolder) || !Directory.Exists(saveFolder))
        {
            return Array.Empty<string>();
        }

        try
        {
            return game.SelectionMode switch
            {
                SaveSelectionMode.Filter => CollectByFilter(
                    saveFolder, game.FileFilter, game.FileExcludeFilter),
                SaveSelectionMode.SingleFile => CollectSingleFile(saveFolder, game.SingleFilePath),
                SaveSelectionMode.LatestFile => CollectLatestFile(saveFolder),
                _ => Directory.EnumerateFiles(saveFolder, "*", SearchOption.AllDirectories).ToList(),
            };
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }

    private static IReadOnlyList<string> CollectByFilter(
        string saveFolder,
        string? includeFilter,
        string? excludeFilter)
    {
        var includes = SplitPatterns(includeFilter);
        if (includes.Length == 0)
        {
            return Array.Empty<string>();
        }

        var excludes = SplitPatterns(excludeFilter);
        return Directory.EnumerateFiles(saveFolder, "*", SearchOption.AllDirectories)
            .Where(file =>
            {
                var name = Path.GetFileName(file);
                return includes.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true)) &&
                       !excludes.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: true));
            })
            .ToList();
    }

    private static string[] SplitPatterns(string? patterns) =>
        string.IsNullOrWhiteSpace(patterns)
            ? Array.Empty<string>()
            : patterns.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IReadOnlyList<string> CollectSingleFile(string saveFolder, string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return Array.Empty<string>();
        }

        var fullPath = Path.Combine(saveFolder, relativePath);
        return File.Exists(fullPath) ? new[] { fullPath } : Array.Empty<string>();
    }

    private static IReadOnlyList<string> CollectLatestFile(string saveFolder)
    {
        var latest = Directory
            .EnumerateFiles(saveFolder, "*", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path))
            .OrderByDescending(info => info.LastWriteTimeUtc)
            .FirstOrDefault();

        return latest is null ? Array.Empty<string>() : new[] { latest.FullName };
    }

    /// <summary>
    /// Вычисляет «сигнатуру изменений» набора файлов: количество, суммарный размер
    /// и максимальное время последней записи. Используется планировщиком, чтобы
    /// не создавать бэкап, если данные не менялись.
    /// </summary>
    public static string ComputeSignature(GameProfile game)
    {
        var files = CollectFiles(game);
        if (files.Count == 0)
        {
            return "empty";
        }

        long totalSize = 0;
        var maxWriteUtc = DateTime.MinValue;

        foreach (var file in files)
        {
            try
            {
                var info = new FileInfo(file);
                totalSize += info.Length;
                if (info.LastWriteTimeUtc > maxWriteUtc)
                {
                    maxWriteUtc = info.LastWriteTimeUtc;
                }
            }
            catch (Exception)
            {
                // Файл мог исчезнуть между перечислением и чтением — пропускаем.
            }
        }

        return $"{files.Count}:{totalSize}:{maxWriteUtc.Ticks}";
    }
}
