using System.Windows;
using System.Windows.Media;

namespace CertifBuddy.Desktop;

/// <summary>
/// Attaches a <c>@magellan/icons</c> outline (24×24 geometry, drawn with a 1.5 stroke) to a control whose
/// template renders it, such as the SideNav items.
/// </summary>
public static class MagellanIcon
{
    public static readonly DependencyProperty GeometryProperty =
        DependencyProperty.RegisterAttached(
            "Geometry",
            typeof(Geometry),
            typeof(MagellanIcon),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static Geometry? GetGeometry(DependencyObject element) =>
        (Geometry?)element.GetValue(GeometryProperty);

    public static void SetGeometry(DependencyObject element, Geometry? value) =>
        element.SetValue(GeometryProperty, value);
}
