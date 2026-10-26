using CertifBuddy.Core;
using CertifBuddy.Desktop;
using System.Windows.Media;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StatisticsPieChartDataTests
{
    [TestMethod]
    public void Create_MapsCardStatesToSeparatePieSlicesAndLocalizedLabels()
    {
        var chart = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(2, 1, 1),
            "fr");

        Assert.AreEqual(4, chart.Total);
        Assert.HasCount(3, chart.Slices);
        CollectionAssert.AreEqual(
            new[] { 2, 1, 1 },
            chart.Slices.Select(slice => slice.Count).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Non vues: 2", "À réviser: 1", "Apprises: 1" },
            chart.Slices.Select(slice => slice.AccessibleDescription).ToArray());
        Assert.IsTrue(chart.Slices.All(slice => slice.Geometry.GetType() == typeof(PathGeometry)));
    }

    [TestMethod]
    public void Create_UsesFullCircleForSingleStatusAndNoSlicesForEmptyPackages()
    {
        var onlyLearned = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(0, 0, 3),
            "en");
        var empty = StatisticsPieChartData.Create(
            new PackageCardReviewDistribution(0, 0, 0),
            "en");

        Assert.AreEqual(3, onlyLearned.Total);
        Assert.AreEqual("Learned: 3", Assert.ContainsSingle(onlyLearned.Slices).AccessibleDescription);
        Assert.IsInstanceOfType<EllipseGeometry>(onlyLearned.Slices[0].Geometry);
        Assert.AreEqual(0, empty.Total);
        Assert.IsEmpty(empty.Slices);
    }

    [TestMethod]
    public void Create_RejectsNegativeCardCounts()
    {
        Assert.ThrowsExactly<InvalidDataException>(
            () => StatisticsPieChartData.Create(
                new PackageCardReviewDistribution(-1, 0, 0),
                "en"));
    }
}
