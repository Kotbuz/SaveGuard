using SaveGuard.Core.Models;

namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Режим наблюдения: отслеживает появление процессов игр, запущенных вне SaveGuard
/// (например, напрямую из Steam).
/// </summary>
public interface IProcessWatcher
{
    /// <summary>Включён ли режим наблюдения.</summary>
    bool IsEnabled { get; }

    /// <summary>Событие: обнаружен запущенный процесс игры (передаётся профиль).</summary>
    event EventHandler<GameProfile>? GameProcessDetected;

    /// <summary>Событие: отслеживаемый процесс игры завершился.</summary>
    event EventHandler<GameProfile>? GameProcessExited;

    /// <summary>
    /// Включает или выключает наблюдение и задаёт список игр для отслеживания.
    /// </summary>
    /// <param name="games">Список профилей игр.</param>
    /// <param name="enabled">Включать ли наблюдение.</param>
    void Configure(IEnumerable<GameProfile> games, bool enabled);
}
