namespace SaveGuard.App.Services;

/// <summary>
/// Иконка приложения в системном трее: контекстное меню и уведомления.
/// </summary>
public interface ITrayService : IDisposable
{
    /// <summary>Показывает иконку в трее.</summary>
    void Show();

    /// <summary>Скрывает иконку из трея.</summary>
    void Hide();

    /// <summary>Событие: пользователь выбрал «Открыть».</summary>
    event EventHandler? OpenRequested;

    /// <summary>Событие: пользователь выбрал «Быстрый бэкап».</summary>
    event EventHandler? QuickBackupRequested;

    /// <summary>Событие: пользователь выбрал «Выход».</summary>
    event EventHandler? ExitRequested;

    /// <summary>Показывает всплывающее уведомление.</summary>
    void ShowNotification(string title, string message);
}
