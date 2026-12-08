using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using System.Windows;

namespace SaveGuard.App.Services;

/// <summary>
/// Реализация системных уведомлений Windows (тостов).
/// Работает и для обычного (непакетированного) приложения — библиотека
/// регистрирует ярлык приложения в меню «Пуск» с AppUserModelID.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly IConfigStore _configStore;
    private readonly ILogger<NotificationService> _logger;
    private bool _disposed;

    public NotificationService(IConfigStore configStore, ILogger<NotificationService> logger)
    {
        _configStore = configStore;
        _logger = logger;
    }

    public void Notify(NotificationCategory category, string title, string message, bool force = false)
    {
        if (_disposed)
        {
            return;
        }

        AppSettings settings;
        try
        {
            settings = _configStore.Load();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось прочитать настройки для уведомления");
            return;
        }

        // Мастер-переключатель и галочка конкретной категории.
        if (!settings.NotificationsEnabled || !IsCategoryEnabled(settings, category))
        {
            return;
        }

        // Не мешать, если окно активно на переднем плане (кроме важных — ошибок).
        if (!force)
        {
            var mainWindow = Application.Current?.MainWindow;
            if (mainWindow is { IsActive: true })
            {
                return;
            }
        }

        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось показать системное уведомление");
        }
    }

    public void ShowTest()
    {
        try
        {
            new ToastContentBuilder()
                .AddText("SaveGuard — проверка")
                .AddText("Если вы видите это уведомление, системные уведомления работают.")
                .Show();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось показать тестовое уведомление");
        }
    }

    private static bool IsCategoryEnabled(AppSettings settings, NotificationCategory category) =>
        category switch
        {
            NotificationCategory.AutoBackup => settings.NotifyAutoBackup,
            NotificationCategory.QuickBackup => settings.NotifyQuickBackup,
            NotificationCategory.Error => settings.NotifyErrors,
            NotificationCategory.Restore => settings.NotifyRestore,
            NotificationCategory.GameLifecycle => settings.NotifyGameLifecycle,
            _ => false,
        };

    public void Dispose()
    {
        // Подписок на события тостов нет, отдельная очистка не требуется.
        // Регистрацию AUMID (ярлык/активатор) намеренно не снимаем: она нужна
        // для показа уведомлений при следующих запусках.
        _disposed = true;
    }
}
