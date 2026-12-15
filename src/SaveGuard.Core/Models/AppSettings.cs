namespace SaveGuard.Core.Models;

/// <summary>
/// Глобальные настройки приложения. Хранятся в %AppData%\SaveGuard\config.json.
/// </summary>
public sealed class AppSettings
{
    public AppSettings WithGames(IEnumerable<GameProfile> games)
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.Games = games.ToList();
        return copy;
    }

    public WindowPlacement? MainWindow { get; set; }

    public string Compression { get; set; } = "Optimal";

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

    /// <summary>Запускать приложение сразу в трее без показа главного окна.</summary>
    public bool StartInTray { get; set; }

    /// <summary>
    /// Показывать системные уведомления Windows (мастер-переключатель).
    /// По умолчанию включено.
    /// </summary>
    public bool NotificationsEnabled { get; set; } = true;

    /// <summary>Уведомление при автоматическом бэкапе.</summary>
    public bool NotifyAutoBackup { get; set; } = true;

    /// <summary>Уведомление при быстром сохранении.</summary>
    public bool NotifyQuickBackup { get; set; } = true;

    /// <summary>Уведомление об ошибках (бэкап/восстановление).</summary>
    public bool NotifyErrors { get; set; } = true;

    /// <summary>Уведомление о восстановлении сохранений.</summary>
    public bool NotifyRestore { get; set; } = true;

    /// <summary>Уведомление о запуске и остановке игры.</summary>
    public bool NotifyGameLifecycle { get; set; } = true;

    /// <summary>Глобальная горячая клавиша быстрого бэкапа (например, "Ctrl+Shift+F5").</summary>
    public string? QuickBackupHotkey { get; set; }

    /// <summary>
    /// Проверять обновления при запуске приложения (по умолчанию выключено).
    /// </summary>
    public bool CheckUpdatesOnStartup { get; set; }

    /// <summary>
    /// Тема оформления: "Light", "Dark" или "System" (по умолчанию — системная).
    /// </summary>
    public string Theme { get; set; } = "System";

    /// <summary>
    /// Язык интерфейса: "ru", "en" или "System" (по умолчанию — системный).
    /// </summary>
    public string Language { get; set; } = "System";

    /// <summary>Уровень логирования (Verbose, Debug, Information, Warning, Error).</summary>
    public string LogLevel { get; set; } = "Information";

    /// <summary>Список профилей игр.</summary>
    public List<GameProfile> Games { get; set; } = new();
}

public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool Maximized);
