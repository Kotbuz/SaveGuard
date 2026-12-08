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
    /// Отслеживание ведётся по имени процесса игры, поэтому учитывает случаи,
    /// когда запущенный exe — обёртка/лончер, а реальный игровой процесс
    /// появляется позже (например, после синхронизации Steam Cloud).
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    /// <exception cref="InvalidOperationException">Если игра уже запускается/запущена.</exception>
    void Start(GameProfile game);

    /// <summary>
    /// Корректно завершает процессы указанной игры, если они запущены.
    /// </summary>
    /// <param name="game">Профиль игры.</param>
    void Stop(GameProfile game);
}
