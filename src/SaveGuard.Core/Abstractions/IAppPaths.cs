namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Предоставляет пути к данным приложения (%AppData%\SaveGuard).
/// </summary>
public interface IAppPaths
{
    /// <summary>Корневая папка данных приложения.</summary>
    string RootFolder { get; }

    /// <summary>Папка логов.</summary>
    string LogsFolder { get; }

    /// <summary>Папка с архивами бэкапов.</summary>
    string BackupsFolder { get; }

    /// <summary>Устанавливает папку архивов бэкапов; false означает, что папка недоступна.</summary>
    bool SetBackupsFolder(string? folder);

    /// <summary>Путь к файлу конфигурации config.json.</summary>
    string ConfigFilePath { get; }

    /// <summary>Папка с архивами бэкапов конкретной игры.</summary>
    /// <param name="gameProfileId">Идентификатор профиля игры.</param>
    string GetGameBackupsFolder(Guid gameProfileId);

    /// <summary>Создаёт все необходимые папки, если они отсутствуют.</summary>
    void EnsureCreated();
}
