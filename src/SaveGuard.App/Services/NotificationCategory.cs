namespace SaveGuard.App.Services;

/// <summary>
/// Категории уведомлений. По каждой можно отдельно включить/выключить
/// показ в настройках приложения.
/// </summary>
public enum NotificationCategory
{
    /// <summary>Автоматический бэкап во время игры.</summary>
    AutoBackup,

    /// <summary>Быстрое сохранение (кнопкой, хоткеем, из трея).</summary>
    QuickBackup,

    /// <summary>Ошибка (бэкап/восстановление не удались и т.п.).</summary>
    Error,

    /// <summary>Восстановление сохранений из бэкапа.</summary>
    Restore,

    /// <summary>Запуск и остановка игры.</summary>
    GameLifecycle,
}
