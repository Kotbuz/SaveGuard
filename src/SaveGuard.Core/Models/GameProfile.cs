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

    /// <summary>
    /// Запускать игру через Steam (<c>steam://rungameid/&lt;AppId&gt;</c>), а не напрямую exe.
    /// Нужно играм, которые требуют инициализации Steamworks (иначе
    /// «Steam must be running to play this game (SteamAPI_Init() failed)»).
    /// </summary>
    public bool LaunchViaSteam { get; set; }

    /// <summary>Единственная папка сохранений игры (только сейвы, без настроек).</summary>
    public string SaveFolder { get; set; } = string.Empty;

    /// <summary>Режим выбора файлов для бэкапа (по умолчанию — только последний изменённый файл).</summary>
    public SaveSelectionMode SelectionMode { get; set; } = SaveSelectionMode.LatestFile;

    /// <summary>
    /// Маски файлов, включаемые в бэкап через разделитель ';' (например, "*.sav;*.dat").
    /// Используется при <see cref="SaveSelectionMode.Filter"/>.
    /// </summary>
    public string? FileFilter { get; set; }

    /// <summary>Маски имён файлов, исключаемых из бэкапа (разделитель ';').</summary>
    public string? FileExcludeFilter { get; set; }

    /// <summary>
    /// Относительный путь одного файла внутри папки сохранений.
    /// Используется при <see cref="SaveSelectionMode.SingleFile"/>.
    /// </summary>
    public string? SingleFilePath { get; set; }

    /// <summary>Период автоматического бэкапа (по умолчанию 10 минут).</summary>
    public TimeSpan BackupInterval { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Лимит хранения по количеству архивов (0 — без лимита, по умолчанию 5).</summary>
    public int MaxBackups { get; set; } = 5;

    /// <summary>Лимит хранения по возрасту в днях (0 — без лимита, по умолчанию 7).</summary>
    public int MaxAgeDays { get; set; } = 7;

    /// <summary>Включён ли профиль (участвует ли в бэкапах).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Проверять размер нового бэкапа: если он резко меньше медианы по прошлым
    /// копиям — считать бэкап некорректным и не сохранять (по умолчанию включено).
    /// </summary>
    public bool ValidateBackupSize { get; set; } = true;

    /// <summary>
    /// Допустимое отклонение размера бэкапа от медианы, в процентах
    /// (по умолчанию 30). Бэкап меньше медианы более чем на это значение
    /// считается подозрительным.
    /// </summary>
    public int BackupSizeTolerancePercent { get; set; } = 30;
}
