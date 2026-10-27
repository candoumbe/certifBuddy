using System.Windows.Media;

namespace CertifBuddy.Desktop;

/// <summary>
/// Magellan 2026 brand palette (<c>tokens/color/light/brand.json</c>). These raw values are the same
/// in both colour schemes; semantic roles are defined by <see cref="MagellanColorScheme"/>.
/// </summary>
public static class MagellanPalette
{
    public static readonly Color Navy = Color.FromRgb(0, 0, 130);
    public static readonly Color Midnight = Color.FromRgb(0, 0, 56);
    public static readonly Color Cobalt = Color.FromRgb(37, 67, 185);
    public static readonly Color Azure = Color.FromRgb(74, 133, 246);
    public static readonly Color Indigo = Color.FromRgb(77, 48, 198);
    public static readonly Color IndigoLight = Color.FromRgb(185, 180, 255);
    public static readonly Color Saffron = Color.FromRgb(255, 195, 60);
    public static readonly Color SaffronLight = Color.FromRgb(255, 230, 180);
    public static readonly Color Garnet = Color.FromRgb(173, 26, 72);
    public static readonly Color GarnetLight = Color.FromRgb(234, 170, 190);
    public static readonly Color Ochre = Color.FromRgb(206, 137, 59);
    public static readonly Color OchreLight = Color.FromRgb(252, 196, 144);
    public static readonly Color Brick = Color.FromRgb(204, 75, 58);
    public static readonly Color BrickLight = Color.FromRgb(247, 179, 159);

    // Shadow tint of the elevation tokens (rgba(13, 13, 18, …)).
    public static readonly Color ShadowInk = Color.FromRgb(13, 13, 18);
}
