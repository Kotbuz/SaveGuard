using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Восстанавливает сохранения игры из выбранного архива с страховкой текущего состояния.
/// </summary>
public interface IRestoreService
{
    /// <summary>
    /// Восстанавливает сохранения из указанного бэкапа.
    /// Перед подменой создаёт страховочный бэкап текущего состояния.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    /// <param name="entry">Запись о бэкапе для восстановления.</param>
    /// <param name="createSafetyBackup">Создавать ли страховочный бэкап текущего состояния.</param>
    RestoreResult Restore(GameProfile game, BackupEntry entry, bool createSafetyBackup = true, bool replaceFolder = false);
}
