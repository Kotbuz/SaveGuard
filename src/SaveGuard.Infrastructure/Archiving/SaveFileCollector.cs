using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Archiving;

/// <summary>
/// Определяет набор файлов сохранений для архивации с учётом папки и опционального фильтра.
/// </summary>
internal static class SaveFileCollector
{
    /// <summary>
    /// Возвращает список файлов, которые нужно включить в бэкап.
    /// Если задан <see cref="GameProfile.FileFilter"/> — только подходящие файлы,
    /// иначе — все файлы в папке рекурсивно.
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
            if (!string.IsNullOrWhiteSpace(game.FileFilter))
            {
                var pattern = game.FileFilter.Trim();
                return Directory
                    .EnumerateFiles(saveFolder, pattern, SearchOption.AllDirectories)
                    .ToList();
            }

            return Directory
                .EnumerateFiles(saveFolder, "*", SearchOption.AllDirectories)
                .ToList();
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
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
