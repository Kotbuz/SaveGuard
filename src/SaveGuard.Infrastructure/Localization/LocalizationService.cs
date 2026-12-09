using System.ComponentModel;
using System.Globalization;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.Infrastructure.Localization;

/// <summary>
/// Локализация интерфейса. Хранит строки для поддерживаемых языков (ru/en),
/// определяет язык из системы или по явному выбору и уведомляет об изменениях
/// (чтобы привязки в XAML обновлялись без перезапуска).
/// </summary>
public sealed class LocalizationService : ILocalizationService, INotifyLanguageChanged, INotifyPropertyChanged
{
    public const string Russian = "ru";
    public const string English = "en";

    private readonly Dictionary<string, Dictionary<string, string>> _catalog = new()
    {
        [Russian] = LocalizationStrings.Ru,
        [English] = LocalizationStrings.En,
    };
    private readonly CultureInfo _systemUiCulture;

    public LocalizationService()
    {
        _systemUiCulture = CultureInfo.CurrentUICulture;
        CurrentLanguage = Russian;
    }

    public string CurrentLanguage { get; private set; }

    public event EventHandler? LanguageChanged;
    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key]
    {
        get
        {
            if (_catalog.TryGetValue(CurrentLanguage, out var table) && table.TryGetValue(key, out var value))
            {
                return value;
            }

            // Фолбэк на английский, затем — сам ключ.
            if (_catalog.TryGetValue(English, out var en) && en.TryGetValue(key, out var enValue))
            {
                return enValue;
            }

            return key;
        }
    }

    public string Format(string key, params object[] args)
    {
        var template = this[key];
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    public void Apply(string? language)
    {
        var resolved = Resolve(language);
        if (resolved == CurrentLanguage)
        {
            // Всё равно применяем культуру (могла измениться).
            ApplyCulture(resolved);
            return;
        }

        CurrentLanguage = resolved;
        ApplyCulture(resolved);

        // Обновляем все привязки, использующие индексатор.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private string Resolve(string? language)
    {
        if (string.Equals(language, Russian, StringComparison.OrdinalIgnoreCase))
        {
            return Russian;
        }

        if (string.Equals(language, English, StringComparison.OrdinalIgnoreCase))
        {
            return English;
        }

        // "System" или пусто — по языку Windows.
        var twoLetter = _systemUiCulture.TwoLetterISOLanguageName;
        return string.Equals(twoLetter, Russian, StringComparison.OrdinalIgnoreCase) ? Russian : English;
    }

    private static void ApplyCulture(string language)
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            // Игнорируем — остаёмся на текущей культуре.
        }
    }
}
