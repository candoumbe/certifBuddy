using CertifBuddy.Core;
using CertifBuddy.Desktop;
using System.Windows.Media;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ThemePreferenceTests
{
    [TestMethod]
    [DataRow(ThemePreference.System, false, false)]
    [DataRow(ThemePreference.System, true, true)]
    [DataRow(ThemePreference.Light, true, false)]
    [DataRow(ThemePreference.Dark, false, true)]
    public void UsesDarkScheme_FollowsWindowsOnlyForTheSystemPreference(
        string preference,
        bool systemUsesDarkTheme,
        bool expected)
    {
        Assert.AreEqual(expected, ThemePreference.UsesDarkScheme(preference, systemUsesDarkTheme));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("Dark")]
    [DataRow("auto")]
    public void IsValid_RejectsUnknownPreferences(string? preference)
    {
        Assert.IsFalse(ThemePreference.IsValid(preference));
        if (preference is not null)
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => ThemePreference.UsesDarkScheme(preference, systemUsesDarkTheme: false));
        }
    }

    [TestMethod]
    public void ColorSchemes_PublishTheSameResourceKeysWithTokenValues()
    {
        var light = MagellanColorScheme.Light;
        var dark = MagellanColorScheme.Dark;

        CollectionAssert.AreEquivalent(
            light.ResourceBrushes.Keys.ToArray(),
            dark.ResourceBrushes.Keys.ToArray());
        Assert.IsTrue(light.ResourceBrushes.Values.All(brush => brush.IsFrozen));
        Assert.IsFalse(light.IsDark);
        Assert.IsTrue(dark.IsDark);
        Assert.AreEqual(Color.FromRgb(0xF6, 0xF8, 0xFB), light.ResourceBrushes["PageBackgroundBrush"].Color);
        Assert.AreEqual(MagellanPalette.Navy, light.ResourceBrushes["AccentBrush"].Color);
        Assert.AreEqual(Colors.White, light.ResourceBrushes["AccentContrastBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0x0A, 0x0B, 0x0D), dark.ResourceBrushes["PageBackgroundBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0x14, 0x15, 0x18), dark.ResourceBrushes["SurfaceBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0xF0, 0xF0, 0xF0), dark.ResourceBrushes["PrimaryTextBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0x6F, 0x8C, 0xFF), dark.ResourceBrushes["AccentBrush"].Color);
        Assert.AreEqual(MagellanPalette.Midnight, dark.ResourceBrushes["AccentContrastBrush"].Color);
        Assert.AreEqual(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF), dark.ResourceBrushes["ControlBorderBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0x87, 0x92, 0xA6), light.ResourceBrushes["MagellanFieldBorderBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0x6B, 0x74, 0x87), dark.ResourceBrushes["MagellanFieldBorderBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0xE2, 0xF1, 0xEB), light.ResourceBrushes["MagellanSuccessSurfaceBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0x2F, 0x11, 0x19), dark.ResourceBrushes["MagellanErrorSurfaceBrush"].Color);
        Assert.AreEqual(Color.FromRgb(0xE8, 0xEC, 0xFB), light.ResourceBrushes["MagellanSelectionSubtleBrush"].Color);
    }
}
