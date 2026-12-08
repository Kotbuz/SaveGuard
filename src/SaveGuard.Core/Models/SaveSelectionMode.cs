namespace SaveGuard.Core.Models;

/// <summary>
/// Что именно бэкапить в папке сохранений игры.
/// </summary>
public enum SaveSelectionMode
{
    /// <summary>Все файлы папки (рекурсивно). Может быть большим для игр с историей сохранений.</summary>
    WholeFolder,

    /// <summary>Только файлы, подходящие под маску <see cref="GameProfile.FileFilter"/>.</summary>
    Filter,

    /// <summary>Только один конкретный файл (по относительному пути внутри папки).</summary>
    SingleFile,

    /// <summary>Только самый недавно изменённый файл (актуальное сохранение).</summary>
    LatestFile,
}
