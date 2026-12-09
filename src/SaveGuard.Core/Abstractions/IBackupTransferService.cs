using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>Экспорт и импорт профилей игр вместе с их архивами бэкапов.</summary>
public interface IBackupTransferService
{
    /// <summary>Создаёт переносимый ZIP-пакет для переданных профилей.</summary>
    void Export(string packagePath, IReadOnlyCollection<GameProfile> games);

    /// <summary>Читает и проверяет список профилей из переносимого пакета.</summary>
    IReadOnlyList<GameProfile> ReadProfiles(string packagePath);

    /// <summary>Импортирует архивы для выбранных профилей, сопоставляя исходные и локальные ID.</summary>
    void ImportBackups(string packagePath, IReadOnlyDictionary<Guid, Guid> profileIdMap);
}
