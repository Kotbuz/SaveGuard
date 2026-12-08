namespace SaveGuard.Core.Models;

/// <summary>
/// Игра, найденная в библиотеке Steam.
/// </summary>
public sealed class SteamGame
{
    /// <summary>Steam AppID игры.</summary>
    public string AppId { get; init; } = string.Empty;

    /// <summary>Название игры (из appmanifest).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Полный путь к папке установки игры.</summary>
    public string InstallFolder { get; init; } = string.Empty;
}
