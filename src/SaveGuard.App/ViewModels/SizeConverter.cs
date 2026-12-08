using System.Globalization;
using System.Windows.Data;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// Конвертер размера в байтах в читаемую строку (Б/КБ/МБ/ГБ).
/// </summary>
public sealed class SizeConverter : IValueConverter
{
    /// <summary>Единственный экземпляр для использования в XAML.</summary>
    public static readonly SizeConverter Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is long bytes)
        {
            return MainViewModel.FormatSize(bytes);
        }

        return string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
