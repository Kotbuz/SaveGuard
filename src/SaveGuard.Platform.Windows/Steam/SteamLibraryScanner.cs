using SaveGuard.Infrastructure.Steam;
using System.Text;
using Microsoft.Win32;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;

namespace SaveGuard.Platform.Windows.Steam;

/// <summary>
/// Находит установленный Steam и игры в его библиотеках.
/// </summary>
public sealed class SteamLibraryScanner : ISteamLibraryScanner
{
    private const string SteamRegistryKey = @"SOFTWARE\Valve\Steam";
    private const string SteamRegistryKeyWow64 = @"SOFTWARE\WOW6432Node\Valve\Steam";
    private const string SteamExecutableName = "steam.exe";
    private const string LibraryFoldersFile = "libraryfolders.vdf";
    private const string SteamAppsFolder = "steamapps";
    private const string AppManifestPrefix = "appmanifest_";
    private const string AppManifestExtension = ".acf";

    public bool IsSteamInstalled() => FindSteamRoot() is not null;

    public IReadOnlyList<SteamGame> ScanInstalledGames()
    {
        var steamRoot = FindSteamRoot();
        if (steamRoot is null)
        {
            return Array.Empty<SteamGame>();
        }

        var libraries = FindLibraryFolders(steamRoot);
        var games = new List<SteamGame>();

        foreach (var library in libraries)
        {
            games.AddRange(ReadGamesFromLibrary(library));
        }

        return games
            .GroupBy(g => g.AppId, StringComparer.OrdinalIgnoreCase)
            .Select(grp => grp.First())
            .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Определяет корневую папку Steam через реестр или стандартные пути.
    /// </summary>
    internal static string? FindSteamRoot()
    {
        var fromRegistry = ReadSteamPathFromRegistry();
        if (fromRegistry is not null && IsValidSteamRoot(fromRegistry))
        {
            return fromRegistry;
        }

        foreach (var candidate in GetDefaultSteamRoots())
        {
            if (IsValidSteamRoot(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string? ReadSteamPathFromRegistry()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            foreach (var subKey in new[] { SteamRegistryKey, SteamRegistryKeyWow64 })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
                    using var key = baseKey.OpenSubKey(subKey);
                    if (key?.GetValue("SteamPath") is string path && !string.IsNullOrWhiteSpace(path))
                    {
                        return path;
                    }
                }
                catch (Exception)
                {
                    // Игнорируем недоступные ветки реестра.
                }
            }
        }

        return null;
    }

    private static IEnumerable<string> GetDefaultSteamRoots()
    {
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrEmpty(programFilesX86))
        {
            yield return Path.Combine(programFilesX86, "Steam");
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(programFiles))
        {
            yield return Path.Combine(programFiles, "Steam");
        }
    }

    private static bool IsValidSteamRoot(string path)
    {
        try
        {
            return File.Exists(Path.Combine(path, SteamExecutableName));
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Читает список библиотек Steam из libraryfolders.vdf, включая корневую.
    /// </summary>
    internal static IReadOnlyList<string> FindLibraryFolders(string steamRoot)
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
                if (!string.IsNullOrWhiteSpace(path) && !libraries.Contains(path, StringComparer.OrdinalIgnoreCase))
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
    internal static IReadOnlyList<SteamGame> ReadGamesFromLibrary(string libraryFolder)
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
            manifestFiles = Directory.EnumerateFiles(steamApps, AppManifestPrefix + "*" + AppManifestExtension);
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

            if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(installDir))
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
