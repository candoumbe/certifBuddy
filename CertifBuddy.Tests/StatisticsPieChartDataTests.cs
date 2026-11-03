using CertifBuddy.Core;
using CertifBuddy.Desktop;
using System.Windows.Media;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StatisticsPieChartDataTests
{
    [TestMethod]
    [DataRow("fr", "Non vues", "Niveau", "7,1 %", "3,6 %", "10,7 %", "14,3 %", "17,9 %", "21,4 %", "25 %")]
    [DataRow("en", "Unseen", "Level", "7.1%", "3.6%", "10.7%", "14.3%", "17.9%", "21.4%", "25%")]
    public void Create_MapsAllLevelsToSeparatePieSlicesAndLocalizedLabels(
        string language, string unseenLabel, string levelLabel,
        string unseenPercent, string level0Percent, string level1Percent, string level2Percent,
        string level3Percent, string level4Percent, string level5Percent)
    {
        var chart = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(2, 1, 3, 4, 5, 6, 7),
            language);

        Assert.AreEqual(28, chart.Total);
        Assert.HasCount(7, chart.Slices);
        CollectionAssert.AreEqual(
            new[] { 2, 1, 3, 4, 5, 6, 7 },
            chart.Slices.Select(slice => slice.Count).ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                $"{unseenLabel}: 2 ({unseenPercent})", $"{levelLabel} 0: 1 ({level0Percent})",
                $"{levelLabel} 1: 3 ({level1Percent})", $"{levelLabel} 2: 4 ({level2Percent})",
                $"{levelLabel} 3: 5 ({level3Percent})", $"{levelLabel} 4: 6 ({level4Percent})",
                $"{levelLabel} 5+: 7 ({level5Percent})"
            },
            chart.Slices.Select(slice => slice.AccessibleDescription).ToArray());
        Assert.IsTrue(chart.Slices.All(slice => slice.Geometry.GetType() == typeof(PathGeometry)));
    }

    [TestMethod]
    public void Create_UsesFullCircleForSingleStatusAndNoSlicesForEmptyPackages()
    {
        var onlyLevel5 = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(0, 0, 0, 0, 0, 0, 3),
            "en");
        var empty = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(0, 0, 0, 0, 0, 0, 0),
            "en");

        Assert.AreEqual(3, onlyLevel5.Total);
        Assert.AreEqual("Level 5+: 3 (100%)", Assert.ContainsSingle(onlyLevel5.Slices).AccessibleDescription);
        Assert.IsInstanceOfType<EllipseGeometry>(onlyLevel5.Slices[0].Geometry);
        Assert.AreEqual(0, empty.Total);
        Assert.IsEmpty(empty.Slices);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Create_KeepsLevelColorsStableWhenCategoriesAreEmptyInBothThemes(bool dark)
    {
        var scheme = dark ? MagellanColorScheme.Dark : MagellanColorScheme.Light;
        var full = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(1, 1, 1, 1, 1, 1, 1), "fr", scheme);
        var sparse = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(0, 0, 1, 0, 0, 0, 2), "fr", scheme);

        Assert.HasCount(7, full.Slices.Select(slice => ((SolidColorBrush)slice.Fill).Color).Distinct());
        Assert.HasCount(2, sparse.Slices);
        Assert.AreEqual("Niveau 1", sparse.Slices[0].Label);
        Assert.AreEqual("Niveau 5+", sparse.Slices[1].Label);
        Assert.AreEqual(((SolidColorBrush)full.Slices[2].Fill).Color,
            ((SolidColorBrush)sparse.Slices[0].Fill).Color);
        Assert.AreEqual(((SolidColorBrush)full.Slices[6].Fill).Color,
            ((SolidColorBrush)sparse.Slices[1].Fill).Color);
        Assert.AreEqual(3, sparse.Total);
        Assert.AreEqual("Niveau 1: 1 (33,3 %)", sparse.Slices[0].AccessibleDescription);
        Assert.AreEqual("Niveau 5+: 2 (66,7 %)", sparse.Slices[1].AccessibleDescription);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    public void Create_RejectsNegativeCardCounts(int category)
    {
        var counts = new int[7];
        counts[category] = -1;
        Assert.ThrowsExactly<InvalidDataException>(
            () => StatisticsPieChartData.Create(
                new PackageCardReviewDistribution(
                    counts[0], counts[1], counts[2], counts[3], counts[4], counts[5], counts[6]),
                "en"));
    }
}
