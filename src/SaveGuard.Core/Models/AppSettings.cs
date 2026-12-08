namespace SaveGuard.Core.Models;

/// <summary>
/// Глобальные настройки приложения. Хранятся в %AppData%\SaveGuard\config.json.
/// </summary>
public sealed class AppSettings
{
    /// <summary>Версия схемы конфигурации (для миграций).</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Корневая папка для архивов бэкапов.</summary>
    public string BackupRootFolder { get; set; } = string.Empty;

    /// <summary>Автозапуск при старте Windows (по умолчанию выключен).</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>
    /// Режим наблюдения: ловить игру, запущенную из Steam напрямую
    /// (по умолчанию выключен).
    /// </summary>
    public bool WatchModeEnabled { get; set; }

    /// <summary>Свёртывать окно в трей вместо закрытия.</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>Глобальная горячая клавиша быстрого бэкапа (например, "Ctrl+Shift+F5").</summary>
    public string? QuickBackupHotkey { get; set; }

    /// <summary>Уровень логирования (Verbose, Debug, Information, Warning, Error).</summary>
    public string LogLevel { get; set; } = "Information";

    /// <summary>Список профилей игр.</summary>
    public List<GameProfile> Games { get; set; } = new();
}
