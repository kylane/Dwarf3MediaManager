using System.Globalization;
using System.Windows.Data;

namespace Dwarf3MediaManager.App.Helpers;

/// <summary>
/// Computes how many equal-width UniformGrid columns fit in the bound width without any
/// column dropping below the minimum tile width passed as ConverterParameter.
/// </summary>
public class WidthToColumnsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double width || width <= 0)
        {
            return 1;
        }

        var minTileWidth = parameter is string raw &&
            double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 280;

        return Math.Max(1, (int)(width / minTileWidth));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
