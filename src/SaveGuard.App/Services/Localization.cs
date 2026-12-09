using System.ComponentModel;
using SaveGuard.Core.Abstractions;

namespace SaveGuard.App.Services;

/// <summary>
/// Точка доступа к локализации для XAML-привязок. Это постоянный объект-прокси:
/// он существует всегда (даже во время разбора XAML) и делегирует реальному
/// сервису локализации, который задаётся при старте приложения. При смене языка
/// прокси сообщает об изменении индексатора, поэтому привязки в XAML обновляются.
/// </summary>
public sealed class Localization : INotifyPropertyChanged
{
    /// <summary>Единственный экземпляр-прокси.</summary>
    public static Localization Instance { get; } = new();

    private ILocalizationService? _inner;

    private Localization()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Строка по ключу для текущего языка.</summary>
    public string this[string key] =>
        _inner is not null ? _inner[key] : key;

    /// <summary>Задаёт реальный сервис локализации (вызывается при старте).</summary>
    public void SetService(ILocalizationService service)
    {
        _inner = service;
        if (service is INotifyLanguageChanged notifier)
        {
            notifier.LanguageChanged += (_, _) =>
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        }

        // Сразу сообщаем, что значения доступны.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }
}
