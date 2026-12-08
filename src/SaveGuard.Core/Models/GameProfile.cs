namespace SaveGuard.Core.Models;

/// <summary>
/// Профиль одной игры: что запускать, что бэкапить и с какой периодичностью.
/// </summary>
public sealed class GameProfile
{
    /// <summary>Уникальный идентификатор профиля.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Отображаемое имя игры.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Папка установки игры.</summary>
    public string GameFolder { get; set; } = string.Empty;

    /// <summary>Полный путь к выбранному исполняемому файлу игры.</summary>
    public string ExecutablePath { get; set; } = string.Empty;

    /// <summary>Опциональные аргументы командной строки при запуске.</summary>
    public string? LaunchArguments { get; set; }

    /// <summary>Steam AppID, если игра из Steam (иначе null).</summary>
    public string? SteamAppId { get; set; }

    /// <summary>Единственная папка сохранений игры (только сейвы, без настроек).</summary>
    public string SaveFolder { get; set; } = string.Empty;

    /// <summary>
    /// Опциональное сужение до конкретного файла или маски внутри папки сохранений
    /// (например, "*.sav" или "profile.sav"). Null — бэкапить всю папку.
    /// </summary>
    public string? FileFilter { get; set; }

    /// <summary>Период автоматического бэкапа (по умолчанию 10 минут).</summary>
    public TimeSpan BackupInterval { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Лимит хранения по количеству архивов (0 — без лимита, по умолчанию 5).</summary>
    public int MaxBackups { get; set; } = 5;

    /// <summary>Лимит хранения по возрасту в днях (0 — без лимита, по умолчанию 7).</summary>
    public int MaxAgeDays { get; set; } = 7;

    /// <summary>Включён ли профиль (участвует ли в бэкапах).</summary>
    public bool Enabled { get; set; } = true;
}
