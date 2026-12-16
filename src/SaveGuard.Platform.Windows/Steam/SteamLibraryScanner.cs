using SaveGuard.Infrastructure.Steam;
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

    internal static IReadOnlyList<string> FindLibraryFolders(string steamRoot) =>
        SteamLibraryReader.FindLibraryFolders(steamRoot);

    internal static IReadOnlyList<SteamGame> ReadGamesFromLibrary(string libraryFolder) =>
        SteamLibraryReader.ReadGamesFromLibrary(libraryFolder);
}
