namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Управляет автозапуском приложения вместе с Windows.
/// </summary>
public interface IStartupService
{
    /// <summary>Включён ли автозапуск сейчас.</summary>
    bool IsEnabled { get; }

    /// <summary>Включает или выключает автозапуск.</summary>
    /// <param name="enabled">Включать ли автозапуск.</param>
    void SetEnabled(bool enabled);
}
