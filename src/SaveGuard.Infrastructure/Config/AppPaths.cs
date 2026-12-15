using SaveGuard.Core.Abstractions;

namespace SaveGuard.Infrastructure.Config;

/// <summary>
/// Пути данных приложения в %AppData%\SaveGuard.
/// </summary>
public sealed class AppPaths : IAppPaths
{
    private const string AppFolderName = "SaveGuard";

    public AppPaths()
        : this(Path.Combine(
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

    public bool SetBackupsFolder(string? folder)
    {
        lock (Archiving.BackupService.ArchiveGate) return SetBackupsFolderCore(folder);
    }

    private bool SetBackupsFolderCore(string? folder)
    {
        var defaultFolder = Path.Combine(RootFolder, "backups");

        string? resolved;
        if (string.IsNullOrWhiteSpace(folder))
        {
            resolved = defaultFolder;
        }
        else
        {
            try
            {
                resolved = Path.GetFullPath(folder.Trim());
            }
            catch
            {
                BackupsFolder = defaultFolder;
                return false;
            }
        }

        if (string.Equals(resolved, BackupsFolder, StringComparison.OrdinalIgnoreCase))
        {
            EnsureCreated();
            return true;
        }

        var oldFolder = BackupsFolder;
        try
        {
            if (IsPathInside(resolved, oldFolder))
            {
                throw new InvalidOperationException("Backup folder cannot be inside the current backup folder.");
            }

            Directory.CreateDirectory(resolved);

            if (Directory.Exists(oldFolder) &&
                !IsSamePath(oldFolder, resolved) &&
                !IsPathInside(resolved, oldFolder))
            {
                MoveDirectoryContents(oldFolder, resolved);
            }

            BackupsFolder = resolved;
            EnsureCreated();
            return true;
        }
        catch
        {
            BackupsFolder = defaultFolder;
            EnsureCreated();
            return false;
        }
    }

    public string GetGameBackupsFolder(Guid gameProfileId) =>
        Path.Combine(BackupsFolder, gameProfileId.ToString("N"));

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
        return string.Equals(leftFull, rightFull, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPathInside(string path, string parent)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var fullParent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        return fullPath.StartsWith(fullParent + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
    }

    private static void MoveDirectoryContents(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(file, target, overwrite: true);
        }

        if (Directory.Exists(source))
        {
            Directory.Delete(source, recursive: true);
        }
    }
}
