using System.Windows.Data;
using System.Windows.Markup;

namespace SaveGuard.App.Services;

/// <summary>
/// Markup-расширение для локализации в XAML.
/// Использование: <c>Text="{loc:Loc Games}"</c>. Создаёт привязку к
/// <see cref="Localization.Instance"/> по ключу, поэтому текст обновляется
/// автоматически при смене языка.
/// </summary>
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key)
    {
        Key = key;
    }

    /// <summary>Ключ строки локализации.</summary>
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = Localization.Instance,
            Mode = BindingMode.OneWay,
        };

        return binding.ProvideValue(serviceProvider);
    }
}
