using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Планировщик автоматических бэкапов: пока игра запущена, периодически создаёт
/// резервные копии, но только если сохранения изменились.
/// </summary>
public interface IBackupScheduler
{
    /// <summary>Идёт ли сейчас отслеживание (игра запущена и планировщик активен).</summary>
    bool IsActive { get; }

    /// <summary>Игра, для которой сейчас работает планировщик (null, если не активен).</summary>
    GameProfile? CurrentGame { get; }

    /// <summary>Событие: создан автоматический бэкап (передаётся запись о бэкапе).</summary>
    event EventHandler<BackupEntry>? BackupCreated;

    /// <summary>Событие: бэкап пропущен, так как сохранения не изменились.</summary>
    event EventHandler<GameProfile>? BackupSkipped;

    /// <summary>
    /// Событие: бэкап не создан из-за проверки корректности (например, резко
    /// меньше обычного). Передаётся причина.
    /// </summary>
    event EventHandler<string>? BackupRejected;

    /// <summary>
    /// Запускает периодические бэкапы для указанной игры.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    void Start(GameProfile game);

    /// <summary>Останавливает периодические бэкапы.</summary>
    void Stop();
}
