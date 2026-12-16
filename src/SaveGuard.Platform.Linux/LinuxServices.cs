using Microsoft.Extensions.DependencyInjection;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Steam;
using System.Runtime.Versioning;

[assembly: SupportedOSPlatform("linux")]

namespace SaveGuard.Platform.Linux;

public static class LinuxServices
{
    public static IServiceCollection AddLinuxServices(this IServiceCollection services)
    {
        services.AddSingleton<ISteamLibraryScanner, LinuxLibrary>();
        services.AddSingleton<ISaveFolderScanner, LinuxLibrary>();
        services.AddSingleton<IExecutableFinder, LinuxLibrary>();
        services.AddSingleton<LinuxSessions>();
        services.AddSingleton<IProcessWatcher>(sp => sp.GetRequiredService<LinuxSessions>());
        services.AddSingleton<IGameLauncher>(sp => sp.GetRequiredService<LinuxSessions>());
        return services;
    }
}

public sealed class LinuxLibrary : ISteamLibraryScanner, ISaveFolderScanner, IExecutableFinder
{
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string Xdg(string variable, string fallback) =>
        Environment.GetEnvironmentVariable(variable) is { } path && Path.IsPathFullyQualified(path)
            ? path : Path.Combine(Home, fallback);

    private static IEnumerable<string> Roots()
    {
        var roots = new[]
        {
            Path.Combine(Xdg("XDG_DATA_HOME", ".local/share"), "Steam"),
            Path.Combine(Home, ".local/share/Steam"),
            Path.Combine(Home, ".steam/steam"),
            Path.Combine(Home, ".steam/root"),
            Path.Combine(Home, ".var/app/com.valvesoftware.Steam/data/Steam"),
            Path.Combine(Home, ".var/app/com.valvesoftware.Steam/.local/share/Steam")
        };
        return roots.Where(path => Directory.Exists(Path.Combine(path, "steamapps")))
            .Select(path => Directory.ResolveLinkTarget(path, true)?.FullName ?? path).Distinct();
    }

    private static IEnumerable<string> Libraries() => Roots()
        .SelectMany(SteamLibraryReader.FindLibraryFolders).Where(Path.IsPathFullyQualified).Distinct();

    public bool IsSteamInstalled() => Roots().Any();

    public IReadOnlyList<SteamGame> ScanInstalledGames() => Libraries()
        .SelectMany(SteamLibraryReader.ReadGamesFromLibrary)
        .Where(game => Directory.Exists(game.InstallFolder))
        .DistinctBy(game => game.AppId)
        .OrderBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public IReadOnlyList<string> FindCandidates(string gameName, string gameFolder, string? steamAppId = null)
    {
        var bases = new List<string>
        {
            Xdg("XDG_DATA_HOME", ".local/share"), Xdg("XDG_CONFIG_HOME", ".config"),
            Path.Combine(Home, "Documents"), Path.Combine(Xdg("XDG_CONFIG_HOME", ".config"), "unity3d")
        };
        var results = new HashSet<string>();
        if (ValidId(steamAppId))
        {
            foreach (var library in Libraries())
            {
                var user = Path.Combine(library, "steamapps/compatdata", steamAppId!, "pfx/drive_c/users/steamuser");
                foreach (var folder in new[] { "Documents", "Documents/My Games", "Saved Games", "AppData/Local",
                             "AppData/LocalLow", "AppData/Roaming", "AppData/LocalLow/unity3d" })
                {
                    var path = Path.Combine(user, folder);
                    if (Directory.Exists(path)) bases.Add(ResolveDirectory(path));
                }
            }
            foreach (var root in Roots())
                foreach (var account in Subfolders(Path.Combine(root, "userdata")))
                {
                    var remote = Path.Combine(account, steamAppId!, "remote");
                    if (Directory.Exists(remote)) results.Add(remote);
                }
        }
        if (Path.IsPathFullyQualified(gameFolder))
            foreach (var leaf in new[] { "saves", "Saves", "save", "Save", "Saved/SaveGames" })
            {
                var path = Path.Combine(gameFolder, leaf);
                if (Directory.Exists(path)) results.Add(path);
            }

        static string Normalize(string name) => string.Concat(name.Where(char.IsLetterOrDigit)).ToUpperInvariant();
        var names = new HashSet<string> { Normalize(gameName), Normalize(Path.GetFileName(gameFolder)) };
        names.Remove("");
        foreach (var folder in bases.Distinct())
        {
            foreach (var child in Subfolders(folder))
            {
                if (names.Contains(Normalize(Path.GetFileName(child)))) results.Add(child);
                else if (folder.EndsWith("unity3d") || folder.EndsWith("LocalLow"))
                    foreach (var nested in Subfolders(child))
                        if (names.Contains(Normalize(Path.GetFileName(nested)))) results.Add(nested);
            }
        }
        return results.Order(StringComparer.Ordinal).ToArray();
    }

    internal static bool ValidId(string? id) => !string.IsNullOrEmpty(id) && id.All(char.IsAsciiDigit)
        && uint.TryParse(id, out var value) && value > 0;

    // Proton can link Documents into the user's home. Show the real target before selection.
    private static string ResolveDirectory(string path)
    {
        var current = "/";
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            current = Directory.ResolveLinkTarget(current, true)?.FullName ?? current;
        }
        return current;
    }

    private static string[] Subfolders(string path)
    {
        try
        {
            return Directory.GetDirectories(path, "*", new EnumerationOptions
            {
                IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
            });
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    public IReadOnlyList<string> FindCandidates(string gameFolder, CancellationToken token = default)
    {
        if (!Directory.Exists(gameFolder)) return [];
        var candidates = new List<string>();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        foreach (var file in Directory.EnumerateFiles(gameFolder, "*", options))
        {
            token.ThrowIfCancellationRequested();
            var name = Path.GetFileName(file);
            if (name.Contains(".so", StringComparison.Ordinal) || name.StartsWith("UnityCrashHandler")) continue;
            try
            {
                if ((File.GetUnixFileMode(file) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) == 0)
                    continue;
                using var stream = File.OpenRead(file);
                var first = stream.ReadByte();
                if ((first == 127 && stream.ReadByte() == 'E' && stream.ReadByte() == 'L' && stream.ReadByte() == 'F') ||
                    (first == '#' && stream.ReadByte() == '!')) candidates.Add(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (candidates.Count >= 100) break;
        }
        return candidates.OrderBy(path => path.Length).ToArray();
    }
}
