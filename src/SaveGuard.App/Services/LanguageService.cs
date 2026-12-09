using System.Globalization;
using System.Windows.Data;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.App.Services;

/// <summary>
/// Сервис языка интерфейса. Оборачивает локализацию и сообщает об изменениях.
/// </summary>
public interface ILanguageService
{
    /// <summary>Применяет язык ("ru", "en" или "System").</summary>
    void Apply(string? language);

    /// <summary>Событие: язык изменился.</summary>
    event EventHandler? LanguageChanged;
}

/// <summary>
/// Реализация сервиса языка.
/// </summary>
public sealed class LanguageService : ILanguageService
{
    private readonly ILocalizationService _localization;

    public LanguageService(ILocalizationService localization)
    {
        _localization = localization;
    }

    public event EventHandler? LanguageChanged;

    public void Apply(string? language)
    {
        _localization.Apply(language);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// Конвертер значения перечисления (например, BackupReason, SaveSelectionMode)
/// в локализованный текст по ключу вида "Тип_Значение".
/// </summary>
public sealed class LocalizeEnumConverter : IValueConverter
{
    public static LocalizeEnumConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null)
        {
            return string.Empty;
        }

        var key = value.GetType().Name + "_" + value;
        var text = Localization.Instance[key];
        return text == key ? value.ToString()! : text;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
