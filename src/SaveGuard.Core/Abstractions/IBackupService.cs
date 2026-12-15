using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Движок резервного копирования сохранений: создание архивов, ротация и быстрый бэкап.
/// </summary>
public interface IBackupService
{
    string Compression { set; }
    BackupEntry? CreateSafetyBackup(GameProfile game, IReadOnlyList<string> replacementPaths);
    BackupEntry? CreateIfChanged(GameProfile game, string? baseline, out string signature);
    BackupEntry? CreateIfChanged(GameProfile game) => CreateIfChanged(game, null, out _);

    /// <summary>
    /// Создаёт архив с сохранениями игры согласно её профилю.
    /// </summary>
    /// <param name="game">Профиль игры (папка сохранений, фильтр, лимиты).</param>
    /// <param name="reason">Причина создания бэкапа.</param>
    /// <returns>Запись о созданном бэкапе.</returns>
    BackupEntry CreateBackup(GameProfile game, BackupReason reason);

    /// <summary>
    /// Создаёт (или перезаписывает) «быстрый» бэкап quick.zip для игры.
    /// Быстрый бэкап хранится отдельно и не участвует в ротации.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    /// <returns>Запись о созданном быстром бэкапе.</returns>
    BackupEntry CreateQuickBackup(GameProfile game);

    /// <summary>
    /// Применяет ротацию к обычным бэкапам игры: удаляет архивы, превышающие
    /// лимиты <see cref="GameProfile.MaxBackups"/> и <see cref="GameProfile.MaxAgeDays"/>.
    /// Быстрые бэкапы (quick.zip) не затрагиваются.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    void ApplyRetention(GameProfile game);

    /// <summary>
    /// Возвращает список файлов, которые попадут в следующий бэкап игры
    /// (с учётом папки сохранений и фильтра). Используется для предпросмотра.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    IReadOnlyList<SaveFileInfo> GetBackupFilePreview(GameProfile game, CancellationToken token = default);
}
