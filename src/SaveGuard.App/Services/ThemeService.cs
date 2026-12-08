using System.Windows;
using Microsoft.Win32;

namespace SaveGuard.App.Services;

/// <summary>
/// Применяет тему оформления (светлая/тёмная/системная), подменяя словарь
/// цветов в ресурсах приложения.
/// </summary>
public sealed class ThemeService : IThemeService
{
    private const string LightSource = "Resources/Theme.Light.xaml";
    private const string DarkSource = "Resources/Theme.Dark.xaml";

    /// <summary>Событие: тема изменилась (нужно перерисовать окна).</summary>
    public event EventHandler? ThemeChanged;

    public void Apply(string? theme)
    {
        var isDark = theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => IsSystemDark(),
        };

        var source = isDark ? DarkSource : LightSource;
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var newDictionary = new ResourceDictionary
        {
            Source = new Uri(source, UriKind.Relative),
        };

        var merged = app.Resources.MergedDictionaries;

        // Удаляем ранее загруженный словарь темы — в том числе тот, что задан
        // в App.xaml по умолчанию. Иначе он остаётся в списке и, так как WPF
        // отдаёт приоритет последнему словарю, перекрывает новую тему.
        var oldThemes = merged
            .Where(d => d.Source is not null &&
                        (d.Source.OriginalString.EndsWith("Theme.Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                         d.Source.OriginalString.EndsWith("Theme.Dark.xaml", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var old in oldThemes)
        {
            merged.Remove(old);
        }

        // Тему добавляем первой, чтобы стили контролов (Controls.xaml) могли
        // ссылаться на её цвета через DynamicResource.
        merged.Insert(0, newDictionary);

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Определяет, включена ли тёмная тема в системе (по оформлению приложений).
    /// </summary>
    public static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int i && i == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
