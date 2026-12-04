using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SignalSpotter.Core.Hunt;

namespace SignalSpotter.App.Converters;

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture) =>
        value is null ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NotNullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object parameter, CultureInfo culture) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible when the bound index is one of the '|'-separated indexes in the parameter ("0" or "0|2").</summary>
public sealed class IndexToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is int i && (parameter?.ToString() ?? "").Split('|').Any(s => int.TryParse(s, out var p) && p == i)
            ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible when the bound index differs from the converter parameter.</summary>
public sealed class IndexNotToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is int i && int.TryParse(parameter?.ToString(), out var p) && i == p ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Hunt heat level to its color (blue = cold … red = very close), as in Wi-Rad.</summary>
public sealed class HeatToBrushConverter : IValueConverter
{
    private static readonly Dictionary<HeatLevel, Brush> Brushes = new()
    {
        [HeatLevel.VeryClose] = Frozen(Color.FromRgb(0xFF, 0x5A, 0x4F)),
        [HeatLevel.Hot] = Frozen(Color.FromRgb(0xFF, 0x8A, 0x3D)),
        [HeatLevel.Warm] = Frozen(Color.FromRgb(0xFF, 0xB5, 0x47)),
        [HeatLevel.Cold] = Frozen(Color.FromRgb(0x5F, 0xC3, 0xFF)),
        [HeatLevel.VeryFar] = Frozen(Color.FromRgb(0x7D, 0x98, 0x93)),
    };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is HeatLevel h ? Brushes[h] : DependencyProperty.UnsetValue;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}

/// <summary>Trend direction (+1 closer, -1 further, 0 steady) to a color.</summary>
public sealed class TrendToBrushConverter : IValueConverter
{
    private static readonly Brush Closer = Frozen(Color.FromRgb(0x5C, 0xF2, 0x8A));
    private static readonly Brush Further = Frozen(Color.FromRgb(0xFF, 0x7A, 0x6B));
    // Neutral grey that reads on dark and light themes (UnsetValue would fall back to black).
    private static readonly Brush Steady = Frozen(Color.FromRgb(0x9A, 0xA8, 0xAC));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        1 => Closer,
        -1 => Further,
        _ => Steady,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
