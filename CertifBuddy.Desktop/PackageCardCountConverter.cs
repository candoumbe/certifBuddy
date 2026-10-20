using System.Globalization;
using System.Windows.Data;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public sealed class PackageCardCountConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not int cardCount)
        {
            throw new ArgumentException("A package card count is required.", nameof(value));
        }

        var key = cardCount == 1 ? "PackageCardCount" : "PackageCardCountPlural";
        return UiText.Format(key, UiResources.CurrentLanguage, cardCount);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
