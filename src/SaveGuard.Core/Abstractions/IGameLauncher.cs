using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Запускает игру и отслеживает её процесс.
/// </summary>
public interface IGameLauncher
{
    /// <summary>Идёт ли сейчас отслеживаемая игра.</summary>
    bool IsRunning { get; }

    /// <summary>Запущенный профиль игры (null, если ничего не запущено).</summary>
    GameProfile? RunningGame { get; }

    /// <summary>Событие: игра запущена (передаётся профиль).</summary>
    event EventHandler<GameProfile>? GameStarted;

    /// <summary>Событие: игра завершилась (передаётся профиль).</summary>
    event EventHandler<GameProfile>? GameStopped;

    /// <summary>
    /// Запускает игру по её профилю и начинает отслеживание процесса.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    /// <exception cref="InvalidOperationException">Если игра уже запущена.</exception>
    void Start(GameProfile game);

    /// <summary>
    /// Корректно завершает отслеживаемую игру, если она запущена.
    /// </summary>
    void Stop();
}
