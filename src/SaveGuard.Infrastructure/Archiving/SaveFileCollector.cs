using SaveGuard.Core;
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
    public static IReadOnlyList<SaveFileInfo> DescribeFiles(GameProfile game, CancellationToken token = default)
    {
        var files = CollectFiles(game, token);
        var result = new List<SaveFileInfo>(files.Count);

        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            var info = new FileInfo(file);
            result.Add(new SaveFileInfo
            {
                FullPath = file,
                RelativePath = Path.GetRelativePath(game.SaveFolder, file),
                SizeBytes = info.Length,
                LastWriteUtc = info.LastWriteTimeUtc,
            });
        }

        return result
            .OrderByDescending(f => f.LastWriteUtc)
            .ToList();
    }

    /// <summary>
    /// Возвращает список файлов, которые нужно включить в бэкап,
    /// с учётом <see cref="GameProfile.SelectionMode"/>.
    /// </summary>
    public static IReadOnlyList<string> CollectFiles(GameProfile game, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var saveFolder = game.SaveFolder;

        if (string.IsNullOrWhiteSpace(saveFolder))
        {
            return Array.Empty<string>();
        }

        try
        {
            if (File.GetAttributes(saveFolder).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException(saveFolder);
            return game.SelectionMode switch
            {
                SaveSelectionMode.Filter => CollectByFilter(
                    saveFolder, game.FileFilter, game.FileExcludeFilter, token),
                SaveSelectionMode.SingleFile => CollectSingleFile(saveFolder, game.SingleFilePath),
                SaveSelectionMode.LatestFile => CollectLatestFile(saveFolder, token),
                _ => Enumerate(saveFolder, token).ToList(),
            };
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException && !Directory.Exists(saveFolder))
        {
            return Array.Empty<string>();
        }
    }

    private static IReadOnlyList<string> CollectByFilter(
        string saveFolder,
        string? includeFilter,
        string? excludeFilter, CancellationToken token)
    {
        var includes = SplitPatterns(includeFilter);
        if (includes.Length == 0)
        {
            return Array.Empty<string>();
        }

        var excludes = SplitPatterns(excludeFilter);
        return Enumerate(saveFolder, token)
            .Where(file =>
            {
                var name = Path.GetFileName(file);
                return includes.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: OperatingSystem.IsWindows())) &&
                       !excludes.Any(pattern => FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: OperatingSystem.IsWindows()));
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

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(saveFolder));
        var fullPath = Path.GetFullPath(relativePath, root);
        if (Path.IsPathRooted(relativePath) || (OperatingSystem.IsWindows() && relativePath.Contains(':')) ||
            !fullPath.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar,
                PathRules.Comparison))
        {
            throw new InvalidDataException(relativePath);
        }
        try
        {
            for (var item = fullPath; item != null; item = Path.GetDirectoryName(item))
            {
                if (File.GetAttributes(item).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException(item);
                if (string.Equals(item, root, PathRules.Comparison)) break;
            }
            return new[] { fullPath };
        }
        catch (FileNotFoundException) { return Array.Empty<string>(); }
        catch (DirectoryNotFoundException) { return Array.Empty<string>(); }
    }

    private static IReadOnlyList<string> CollectLatestFile(string saveFolder, CancellationToken token)
    {
        var latest = Enumerate(saveFolder, token)
            .Select(path => new FileInfo(path))
            .OrderByDescending(info => info.LastWriteTimeUtc)
            .FirstOrDefault();

        return latest is null ? Array.Empty<string>() : new[] { latest.FullName };
    }

    private static IEnumerable<string> Enumerate(string folder, CancellationToken token)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(folder));
        while (pending.TryPop(out var directory))
        {
            foreach (var item in directory.EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                if (item.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException(item.FullName);
                if (item is DirectoryInfo subdirectory) pending.Push(subdirectory);
                else yield return item.FullName;
            }
        }
    }

    public static string ComputeSignature(GameProfile game)
    {
        return ComputeSignature(game, CollectFiles(game));
    }

    public static string ComputeSignature(GameProfile game, IReadOnlyList<string> files)
    {
        if (files.Count == 0) return "empty";
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(
            System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var info = new FileInfo(file);
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetRelativePath(game.SaveFolder, file)));
            hash.AppendData(BitConverter.GetBytes(info.Length));
            hash.AppendData(BitConverter.GetBytes(info.LastWriteTimeUtc.Ticks));
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
