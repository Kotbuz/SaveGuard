using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Extensions.Logging;
using SaveGuard.Core.Abstractions;
using SaveGuard.Core.Models;
using System.Runtime.InteropServices;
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
    private readonly ILocalizationService _localization;
    private readonly ILogger<NotificationService> _logger;
    private bool _disposed;

    public NotificationService(
        IConfigStore configStore,
        ILocalizationService localization,
        ILogger<NotificationService> logger)
    {
        _configStore = configStore;
        _localization = localization;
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
            _logger.LogDebug(
                "Уведомление {Category} подавлено: отключено в настройках приложения", category);
            return;
        }

        var isActive = Application.Current?.MainWindow is { IsActive: true };
        var state = QueryUserNotificationState();

        // Автоматические события не показываем, когда окно приложения активно
        // (не мешать). Ручные действия (быстрый бэкап, восстановление, ошибки)
        // показываем всегда — пользователь сам их инициировал.
        var suppressWhenActive = category is NotificationCategory.AutoBackup
            or NotificationCategory.GameLifecycle;

        if (!force && suppressWhenActive && isActive)
        {
            _logger.LogInformation(
                "Уведомление {Category} подавлено: окно приложения активно", category);
            return;
        }

        _logger.LogInformation(
            "Показ уведомления {Category}: окно активно={IsActive}, состояние Windows={State}",
            category, isActive, state);

        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();

            _logger.LogInformation(
                "Системное уведомление показано: {Category} — {Title} | {Message} (состояние Windows {State})",
                category, title, message, state);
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
                .AddText(_localization["TestNotificationTitle"])
                .AddText(_localization["TestNotificationMessage"])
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

    /// <summary>
    /// Спрашивает у Windows текущее состояние уведомлений (для диагностики):
    /// например, разрешены ли они, идёт ли презентация/полноэкранный режим,
    /// включён ли режим «не беспокоить».
    /// </summary>
    private string QueryUserNotificationState()
    {
        try
        {
            var hr = SHQueryUserNotificationState(out var state);
            return hr == 0 ? state.ToString() : $"HRESULT 0x{hr:X8}";
        }
        catch (Exception ex)
        {
            return $"ошибка: {ex.Message}";
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out UserNotificationState state);

    private enum UserNotificationState
    {
        NotPresent = 1,
        Busy = 2,
        RunningD3dFullScreen = 3,
        PresentationMode = 4,
        AcceptsNotifications = 5,
        QuietTime = 6,
        App = 7,
    }

    public void Dispose()
    {
        // Подписок на события тостов нет, отдельная очистка не требуется.
        // Регистрацию AUMID (ярлык/активатор) намеренно не снимаем: она нужна
        // для показа уведомлений при следующих запусках.
        _disposed = true;
    }
}
