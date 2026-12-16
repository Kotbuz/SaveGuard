using SaveGuard.Core;
using System.Text;
using SaveGuard.Core.Models;

namespace SaveGuard.Infrastructure.Steam;

public static class SteamLibraryReader
{
    private const string LibraryFoldersFile = "libraryfolders.vdf";
    private const string SteamAppsFolder = "steamapps";
    private const string AppManifestPrefix = "appmanifest_";
    private const string AppManifestExtension = ".acf";

    /// <summary>
    /// Читает список библиотек Steam из libraryfolders.vdf, включая корневую.
    /// </summary>
    public static IReadOnlyList<string> FindLibraryFolders(string steamRoot)
    {
        var libraries = new List<string> { steamRoot };

        var libraryFoldersPath = Path.Combine(steamRoot, SteamAppsFolder, LibraryFoldersFile);
        if (!File.Exists(libraryFoldersPath))
        {
            return libraries;
        }

        try
        {
            var text = File.ReadAllText(libraryFoldersPath, Encoding.UTF8);
            var root = ValveKeyValuesParser.Parse(text);
            var libraryFolders = root.GetChild("libraryfolders");
            if (libraryFolders is null)
            {
                return libraries;
            }

            foreach (var child in libraryFolders.Children.Values)
            {
                // Каждая библиотека — объект с полем "path".
                var path = child.GetValue("path");
                if (!string.IsNullOrWhiteSpace(path) && !libraries.Contains(path, PathRules.Comparer))
                {
                    libraries.Add(path);
                }
            }
        }
        catch (Exception)
        {
            // Повреждённый VDF — используем только корневую библиотеку.
        }

        return libraries;
    }

    /// <summary>
    /// Читает игры (appmanifest_*.acf) из папки steamapps одной библиотеки.
    /// </summary>
    public static IReadOnlyList<SteamGame> ReadGamesFromLibrary(string libraryFolder)
    {
        var games = new List<SteamGame>();
        var steamApps = Path.Combine(libraryFolder, SteamAppsFolder);

        if (!Directory.Exists(steamApps))
        {
            return games;
        }

        IEnumerable<string> manifestFiles;
        try
        {
            manifestFiles = Directory.GetFiles(steamApps, AppManifestPrefix + "*" + AppManifestExtension);
        }
        catch (Exception)
        {
            return games;
        }

        foreach (var manifest in manifestFiles)
        {
            var game = ReadGameFromManifest(manifest);
            if (game is not null)
            {
                games.Add(game);
            }
        }

        return games;
    }

    private static SteamGame? ReadGameFromManifest(string manifestPath)
    {
        try
        {
            var text = File.ReadAllText(manifestPath, Encoding.UTF8);
            var root = ValveKeyValuesParser.Parse(text);
            var appState = root.GetChild("AppState");
            if (appState is null)
            {
                return null;
            }

            var appId = appState.GetValue("appid");
            var name = appState.GetValue("name");
            var installDir = appState.GetValue("installdir");

            if (string.IsNullOrWhiteSpace(appId) || !appId.All(char.IsAsciiDigit) ||
                string.IsNullOrWhiteSpace(installDir) || installDir is "." or ".." ||
                installDir.IndexOfAny(['/', '\\']) >= 0)
            {
                return null;
            }

            var libraryFolder = Path.GetDirectoryName(Path.GetDirectoryName(manifestPath));
            if (libraryFolder is null)
            {
                return null;
            }

            var installFolder = Path.Combine(libraryFolder, SteamAppsFolder, "common", installDir);

            return new SteamGame
            {
                AppId = appId,
                Name = string.IsNullOrWhiteSpace(name) ? installDir : name,
                InstallFolder = installFolder,
            };
        }
        catch (Exception)
        {
            return null;
        }
    }
}
