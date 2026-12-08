namespace SaveGuard.App.Services;

/// <summary>
/// Информация о доступном обновлении.
/// </summary>
public sealed record AppUpdateInfo(string Version);

/// <summary>
/// Проверка и установка обновлений приложения (через Velopack).
/// </summary>
public interface IUpdateService
{
    /// <summary>Текущая установленная версия.</summary>
    string CurrentVersion { get; }

    /// <summary>Запущено ли приложение из установленной (Velopack) версии.</summary>
    bool IsInstalled { get; }

    /// <summary>
    /// Проверяет наличие новой версии. Возвращает null, если обновлений нет
    /// или проверка недоступна.
    /// </summary>
    Task<AppUpdateInfo?> CheckForUpdatesAsync();

    /// <summary>
    /// Скачивает и применяет найденное обновление (приложение перезапустится).
    /// </summary>
    Task DownloadAndApplyAsync();
}
