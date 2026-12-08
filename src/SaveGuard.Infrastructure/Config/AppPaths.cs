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

    public string BackupsFolder { get; }

    public string ConfigFilePath { get; }

    public string GetGameBackupsFolder(Guid gameProfileId) =>
        Path.Combine(BackupsFolder, gameProfileId.ToString("N"));

    public void EnsureCreated()
    {
        Directory.CreateDirectory(RootFolder);
        Directory.CreateDirectory(LogsFolder);
        Directory.CreateDirectory(BackupsFolder);
    }
}
