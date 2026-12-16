using SaveGuard.Core;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.Infrastructure.Config;

/// <summary>
/// Пути данных приложения в %AppData%\SaveGuard.
/// </summary>
public sealed class AppPaths : IAppPaths
{
    private static string GetLinuxDataRoot()
    {
        var data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(data) && Path.IsPathFullyQualified(data)) return data;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
    }

    private const string AppFolderName = "SaveGuard";

    public AppPaths()
        : this(Path.Combine(
            OperatingSystem.IsLinux() ? GetLinuxDataRoot() :
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            AppFolderName))
    {
    }

    /// <summary>
    /// Создаёт пути с указанной корневой папкой (используется в тестах).
    /// </summary>
    public AppPaths(string rootFolder)
    {
        RootFolder = rootFolder;
        LogsFolder = Path.Combine(RootFolder, "logs");
        BackupsFolder = Path.Combine(RootFolder, "backups");
        ConfigFilePath = Path.Combine(RootFolder, "config.json");
    }

    public string RootFolder { get; }

    public string LogsFolder { get; }

    public string BackupsFolder { get; private set; }

    public string ConfigFilePath { get; }

    internal Action? BeforeAccess { get; set; }

    internal void UseExistingBackupsFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        if (!Path.IsPathFullyQualified(folder)) throw new InvalidDataException(folder);
        BackupsFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
    }

    internal void ChangeBackupLocation(string folder, Action saveConfig)
    {
        if (!Path.IsPathFullyQualified(folder)) throw new InvalidDataException(folder);
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (IsSamePath(target, BackupsFolder))
        {
            saveConfig();
            return;
        }
        if (IsPathInside(target, BackupsFolder) || IsPathInside(BackupsFolder, target))
            throw new InvalidOperationException("Папки архивов не должны быть вложены друг в друга.");

        // Old WPF clients migrate the default directory on startup. Leaving stale ZIPs there can overwrite newer backups.
        Directory.CreateDirectory(target);
        var moved = new Stack<(string Source, string Target)>();
        try
        {
            if (Directory.Exists(BackupsFolder))
            {
                foreach (var dir in new DirectoryInfo(BackupsFolder).EnumerateDirectories())
                {
                    if (!Guid.TryParseExact(dir.Name, "N", out _)) continue;
                    if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException(dir.FullName);
                    var destination = Directory.CreateDirectory(Path.Combine(target, dir.Name));
                    if (destination.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException(destination.FullName);
                    foreach (var file in dir.EnumerateFiles("*.zip"))
                    {
                        if (file.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException(file.FullName);
                        var path = Path.Combine(destination.FullName, file.Name);
                        File.Move(file.FullName, path);
                        moved.Push((file.FullName, path));
                    }
                }
            }
            saveConfig();
            BackupsFolder = target;
        }
        catch
        {
            foreach (var (source, path) in moved) File.Move(path, source);
            throw;
        }
    }

    public string GetGameBackupsFolder(Guid gameProfileId)
    {
        BeforeAccess?.Invoke();
        return Path.Combine(BackupsFolder, gameProfileId.ToString("N"));
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(RootFolder);
        Directory.CreateDirectory(LogsFolder);
        Directory.CreateDirectory(BackupsFolder);
    }

    private static bool IsSamePath(string left, string right)
    {
        var leftFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(left));
        var rightFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(right));
        return string.Equals(leftFull, rightFull, PathRules.Comparison);
    }

    private static bool IsPathInside(string path, string parent)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var fullParent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        return fullPath.StartsWith(fullParent + Path.DirectorySeparatorChar,
            PathRules.Comparison);
    }
}
