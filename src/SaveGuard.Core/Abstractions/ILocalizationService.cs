namespace SaveGuard.Core.Abstractions;

/// <summary>
/// Локализация строк интерфейса. Возвращает текст по ключу для текущего языка.
/// </summary>
public interface ILocalizationService
{
    /// <summary>Текущий язык: "ru" или "en".</summary>
    string CurrentLanguage { get; }

    /// <summary>Строка по ключу для текущего языка (или сам ключ, если не найден).</summary>
    string this[string key] { get; }

    /// <summary>Строка по ключу с подстановкой параметров (string.Format).</summary>
    string Format(string key, params object[] args);

    /// <summary>Устанавливает язык ("ru", "en" или "System").</summary>
    void Apply(string? language);

    /// <summary>Событие: язык изменился.</summary>
    event EventHandler? LanguageChanged;
}

/// <summary>Внутренний маркер уведомления об изменении языка.</summary>
public interface INotifyLanguageChanged
{
    event EventHandler? LanguageChanged;
}
