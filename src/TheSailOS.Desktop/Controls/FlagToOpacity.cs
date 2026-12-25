using System.Globalization;
using Avalonia.Data.Converters;

namespace TheSailOS.Desktop.Controls;

/// <summary>Hides something but keeps its place.</summary>
public sealed class FlagToOpacity : IValueConverter
{
    public static FlagToOpacity Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? 1.0 : 0.0;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
