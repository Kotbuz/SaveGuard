namespace SaveGuard.App.Services;

/// <summary>
/// Управление темой оформления приложения.
/// </summary>
public interface IThemeService
{
    /// <summary>Применяет тему: "Light", "Dark" или "System".</summary>
    void Apply(string? theme);

    /// <summary>Событие: тема изменилась.</summary>
    event EventHandler? ThemeChanged;
}
