using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SaveGuard.App.ViewModels;

/// <summary>
/// Конвертер bool → Visibility (true → Visible, false → Collapsed).
/// </summary>
public sealed class BooleanToVisibilityConverter : IValueConverter
{
    /// <summary>Единственный экземпляр для использования в XAML.</summary>
    public static readonly BooleanToVisibilityConverter Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Visibility.Visible;
}
