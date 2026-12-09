using System.Globalization;
using System.Windows.Data;

namespace SaveGuard.App.Services;

public sealed class UtcToLocalDateTimeConverter : IValueConverter
{
    public static UtcToLocalDateTimeConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            DateTime dateTime => dateTime.ToLocalTime(),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToLocalTime().DateTime,
            _ => Binding.DoNothing,
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
