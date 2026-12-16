using SaveGuard.Core.Abstractions;

namespace SaveGuard.Platform.Windows.Archiving;

/// <summary>Ищет вероятные папки сохранений в стандартных Windows-каталогах и папке игры.</summary>
public sealed class SaveFolderScanner : ISaveFolderScanner
{
    private const int MaxDirectoriesPerRoot = 2500;
    private const int MaxGameFolderDepth = 4;

    private static readonly string[] SaveDirectoryMarkers =
    {
        "save", "saves", "savedgames", "savegames", "profiles", "userdata", "remote",
    };

    private readonly IReadOnlyList<string> _standardRoots;

    public SaveFolderScanner()
        : this(GetStandardRoots())
    {
    }

    internal SaveFolderScanner(IReadOnlyList<string> standardRoots)
    {
        _standardRoots = standardRoots;
    }

    public IReadOnlyList<string> FindCandidates(string gameName, string gameFolder, string? steamAppId = null)
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedGameName = Normalize(gameName);

        foreach (var root in _standardRoots)
        {
            FindMatchingFolders(root, normalizedGameName, candidates);
        }

        if (!string.IsNullOrWhiteSpace(gameFolder) && Directory.Exists(gameFolder))
        {
            FindGameSaveFolders(gameFolder, normalizedGameName, candidates);
        }

        return candidates
            .Where(HasFiles)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void FindMatchingFolders(
        string root,
        string normalizedGameName,
        ISet<string> candidates)
    {
        if (string.IsNullOrWhiteSpace(normalizedGameName) || !Directory.Exists(root))
        {
            return;
        }

        var queue = new Queue<(string Path, int Depth)>();
        queue.Enqueue((root, 0));
        var visited = 0;
        while (queue.Count > 0 && visited < MaxDirectoriesPerRoot)
        {
            var (path, depth) = queue.Dequeue();
            if (depth >= 2)
            {
                continue;
            }

            foreach (var child in EnumerateDirectories(path).Take(MaxDirectoriesPerRoot - visited))
            {
                visited++;
                var name = Normalize(Path.GetFileName(child));
                if (name.Contains(normalizedGameName, StringComparison.Ordinal) ||
                    (normalizedGameName.Length >= 4 &&
                     normalizedGameName.Contains(name, StringComparison.Ordinal)))
                {
                    candidates.Add(child);
                }

                if (visited >= MaxDirectoriesPerRoot)
                {
                    break;
                }

                queue.Enqueue((child, depth + 1));
            }
        }
    }

    private static void FindGameSaveFolders(
        string gameFolder,
        string normalizedGameName,
        ISet<string> candidates)
    {
        var queue = new Queue<(string Path, int Depth)>();
        queue.Enqueue((gameFolder, 0));
        var visited = 0;
        while (queue.Count > 0 && visited < MaxDirectoriesPerRoot)
        {
            var (path, depth) = queue.Dequeue();
            if (depth >= MaxGameFolderDepth)
            {
                continue;
            }

            foreach (var child in EnumerateDirectories(path).Take(MaxDirectoriesPerRoot - visited))
            {
                visited++;
                var name = Normalize(Path.GetFileName(child));
                if (SaveDirectoryMarkers.Contains(name, StringComparer.Ordinal) ||
                    (!string.IsNullOrEmpty(normalizedGameName) &&
                     name.Contains(normalizedGameName, StringComparison.Ordinal)))
                {
                    candidates.Add(child);
                }

                if (visited >= MaxDirectoriesPerRoot)
                {
                    break;
                }

                queue.Enqueue((child, depth + 1));
            }
        }
    }

    private static IEnumerable<string> EnumerateDirectories(string path)
    {
        try
        {
            return Directory.EnumerateDirectories(path).ToArray();
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    private static bool HasFiles(string path)
    {
        try
        {
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Take(1).Any();
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static IReadOnlyList<string> GetStandardRoots()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var localLow = string.IsNullOrWhiteSpace(local)
            ? string.Empty
            : Path.GetFullPath(Path.Combine(local, "..", "LocalLow"));
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var savedGames = string.IsNullOrWhiteSpace(userProfile)
            ? string.Empty
            : Path.Combine(userProfile, "Saved Games");

        return new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                savedGames,
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                local,
                localLow,
            }
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
