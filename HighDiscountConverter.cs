using System.Globalization;
using System.Windows.Data;

namespace ShoeStoreApp;

/// <summary>
/// Возвращает true, если скидка больше 15% — для подсветки строки в таблице.
/// </summary>
public sealed class HighDiscountConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is decimal discount)
        {
            return discount > 15m;
        }

        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
