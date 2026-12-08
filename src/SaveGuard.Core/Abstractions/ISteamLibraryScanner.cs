using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Находит установленный Steam и игры в его библиотеках.
/// </summary>
public interface ISteamLibraryScanner
{
    /// <summary>
    /// Определяет, установлен ли Steam на этом компьютере.
    /// </summary>
    bool IsSteamInstalled();

    /// <summary>
    /// Возвращает список игр, установленных во всех библиотеках Steam.
    /// Если Steam не найден — пустой список.
    /// </summary>
    IReadOnlyList<SteamGame> ScanInstalledGames();
}
