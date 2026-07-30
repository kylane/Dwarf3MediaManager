using System.Globalization;
using System.Windows.Data;
using MaterialDesignThemes.Wpf;

namespace Dwarf3MediaManager.App.Helpers;

/// <summary>Converts a 0-5 Rating int into a filled/outline star icon for the given star position (ConverterParameter).</summary>
public class RatingToStarKindConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var rating = value is int i ? i : 0;
        var position = parameter is string s && int.TryParse(s, out var p) ? p : 0;
        return rating >= position ? PackIconKind.Star : PackIconKind.StarOutline;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
