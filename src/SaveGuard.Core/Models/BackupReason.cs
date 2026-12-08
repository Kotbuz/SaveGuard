namespace SaveGuard.Core.Models;

/// <summary>
/// Причина создания резервной копии.
/// </summary>
public enum BackupReason
{
    /// <summary>Автоматический бэкап по таймеру во время работы игры.</summary>
    Auto,

    /// <summary>Ручной бэкап, созданный пользователем по кнопке.</summary>
    Manual,

    /// <summary>Страховочный бэкап текущего состояния перед восстановлением.</summary>
    PreRestore,

    /// <summary>«Быстрый» бэкап (отдельный quick.zip, вне ротации).</summary>
    Quick,
}
