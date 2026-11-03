using System.Reflection;
using System.Windows;
using System.Windows.Media;
using CertifBuddy.Desktop;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StatisticsTimelineLineChartTests
{
    [STATestMethod]
    public void GetTooltipText_ReturnsTheNearestTimelinePeriodWithinThePlot()
    {
        var chart = new StatisticsTimelineLineChart
        {
            Periods =
            [
                new("Day 1", 2, 8, "Day 1, 2 Presentations"),
                new("Day 2", 5, 8, "Day 2, 5 Presentations"),
                new("Day 3", 1, 8, "Day 3, 1 Presentation")
            ]
        };
        chart.Measure(new Size(600, 232));
        chart.Arrange(new Rect(0, 0, 600, 232));

        Assert.AreEqual("Day 2, 5 Presentations", chart.GetTooltipText(new Point(317, 100)));
        Assert.IsNull(chart.GetTooltipText(new Point(20, 100)));
        Assert.IsNull(chart.GetTooltipText(new Point(317, 210)));
    }

    [STATestMethod]
    public void HitTest_ReceivesMouseOverEmptyChartArea()
    {
        var chart = new StatisticsTimelineLineChart
        {
            Periods = [new("Day 1", 0, 8, "Day 1, 0 Presentations")]
        };
        chart.Measure(new Size(600, 232));
        chart.Arrange(new Rect(0, 0, 600, 232));

        Assert.AreSame(chart, VisualTreeHelper.HitTest(chart, new Point(300, 30))?.VisualHit);
    }

    [STATestMethod]
    public void GetTooltipText_ShowsLocalizedLevelDistributionForHoveredPeriod()
    {
        var day = new DateOnly(2026, 11, 1);
        var chart = new StatisticsTimelineLineChart
        {
            UiLanguage = "fr",
            Periods = [new("1 nov. 2026", 3, 8, "3 cartes")],
            LevelPeriods =
            [
                new(day, day, new(1, 2, 0, 0, 0, 0, 0))
            ]
        };
        chart.Measure(new Size(600, 232));
        chart.Arrange(new Rect(0, 0, 600, 232));

        Assert.AreEqual(
            "1 nov. 2026"
                + Environment.NewLine + "Non vues: 1"
                + Environment.NewLine + "Niveau 0: 2"
                + Environment.NewLine + "Niveau 1: 0"
                + Environment.NewLine + "Niveau 2: 0"
                + Environment.NewLine + "Niveau 3: 0"
                + Environment.NewLine + "Niveau 4: 0"
                + Environment.NewLine + "Niveau 5+: 0",
            chart.GetTooltipText(new Point(300, 100)));
    }

    [STATestMethod]
    public void Render_StacksSevenLevelCurvesFromUnseenToFiveUsingCardCounts()
    {
        var day = new DateOnly(2026, 11, 1);
        var chart = new StatisticsTimelineLineChart
        {
            Periods = [new("Day 1", 7, 8, "Cards"), new("Day 2", 7, 8, "Cards")],
            LevelPeriods =
            [
                new(day, day, new(1, 1, 1, 1, 1, 1, 1)),
                new(day.AddDays(1), day.AddDays(1), new(0, 0, 0, 0, 0, 0, 7))
            ]
        };
        chart.Measure(new Size(600, 232));
        chart.Arrange(new Rect(0, 0, 600, 232));
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            typeof(StatisticsTimelineLineChart)
                .GetMethod("OnRender", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(chart, [context]);
        }

        var plot = drawing.Children.OfType<DrawingGroup>().Single();
        var lines = plot.Children.OfType<GeometryDrawing>().Where(item => item.Pen?.Thickness == 2).ToArray();
        Assert.HasCount(7, lines);
        for (var index = 0; index < 7; index++)
        {
            var geometry = PathGeometry.CreateFromGeometry(lines[index].Geometry);
            Assert.AreEqual(190 - 176d * (index + 1) / 8, geometry.Figures[0].StartPoint.Y, 0.001);
            Assert.AreEqual(46d, geometry.Figures[0].StartPoint.X, 0.001);
            Assert.IsFalse(geometry.Figures[0].IsClosed);
        }

        Assert.AreEqual(190 - 176d * 7 / 8, lines[^1].Geometry.Bounds.Top, 0.001);
        Assert.AreEqual(0d, lines[^1].Geometry.Bounds.Height, 0.001,
            "The top curve remains the card total, not the number of reviews.");
    }

    [STATestMethod]
    [DataRow(new[] { 0, 0, 5 })]
    [DataRow(new[] { 5, 0, 0, 5 })]
    [DataRow(new[] { 0, 5, 0 })]
    [DataRow(new[] { 0, 0, 0 })]
    public void Render_ConnectsCountsWithStraightSegmentsWithoutGoingBelowZero(int[] counts)
    {
        var chart = new StatisticsTimelineLineChart
        {
            Periods = counts.Select(count =>
                new StatisticsTimelineChartPeriod("Day", count, 6, "Presentations")).ToArray()
        };
        chart.Measure(new Size(600, 232));
        chart.Arrange(new Rect(0, 0, 600, 232));
        var drawing = new DrawingGroup();

        using (var context = drawing.Open())
        {
            typeof(StatisticsTimelineLineChart)
                .GetMethod("OnRender", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(chart, [context]);
        }

        var plot = drawing.Children.OfType<DrawingGroup>().Single();
        var line = plot.Children.OfType<GeometryDrawing>()
            .Single(item => item.Pen?.Thickness == 2.5);
        var geometry = PathGeometry.CreateFromGeometry(line.Geometry);
        Assert.HasCount(1, geometry.Figures);
        var figure = geometry.Figures[0];
        var vertices = new List<Point> { figure.StartPoint };
        foreach (var segment in figure.Segments)
        {
            if (segment is PolyLineSegment polyline)
            {
                vertices.AddRange(polyline.Points);
            }
            else
            {
                Assert.IsInstanceOfType<LineSegment>(segment);
                vertices.Add(((LineSegment)segment).Point);
            }
        }

        Assert.HasCount(counts.Length, vertices);
        for (var index = 0; index < counts.Length; index++)
        {
            Assert.AreEqual(46 + 542d * index / (counts.Length - 1), vertices[index].X, 0.001);
            Assert.AreEqual(190 - 176d * counts[index] / 6, vertices[index].Y, 0.001);
        }

        Assert.IsFalse(figure.IsClosed);
        Assert.IsLessThanOrEqualTo(190d, line.Geometry.Bounds.Bottom,
            "The line must not overshoot the zero baseline.");
    }
}
