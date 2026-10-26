using System.Reflection;
using System.Windows;
using System.Windows.Media;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StatisticsTimelineLineChartTests
{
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
