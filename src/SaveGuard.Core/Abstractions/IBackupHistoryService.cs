using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Предоставляет историю резервных копий игры (по содержимому папки бэкапов).
/// </summary>
public interface IBackupHistoryService
{
    /// <summary>
    /// Возвращает список бэкапов игры, отсортированный от новых к старым.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    /// <param name="cancellationToken">Отмена при переключении игры.</param>
    IReadOnlyList<BackupEntry> GetHistory(GameProfile game, CancellationToken cancellationToken = default);

    /// <summary>
    /// Удаляет указанный архив бэкапа.
    /// </summary>
    /// <param name="entry">Запись о бэкапе.</param>
    void Delete(BackupEntry entry);
}
