namespace SaveGuard.App.Services;

/// <summary>
/// Системные уведомления Windows (тосты) с настройками по категориям.
/// </summary>
public interface INotificationService : IDisposable
{
    /// <summary>
    /// Показывает системное уведомление, если оно разрешено настройками и окно
    /// неактивно. Все проверки выполняются внутри — вызывающему коду достаточно
    /// вызвать метод.
    /// </summary>
    /// <param name="category">Категория уведомления (какие галочки учитывать).</param>
    /// <param name="title">Заголовок.</param>
    /// <param name="message">Текст.</param>
    /// <param name="force">Показать даже при активном окне (для ошибок).</param>
    void Notify(NotificationCategory category, string title, string message, bool force = false);

    /// <summary>
    /// Показывает тестовое системное уведомление, игнорируя настройки.
    /// Используется кнопкой «Проверить уведомление» в настройках.
    /// </summary>
    void ShowTest();
}
