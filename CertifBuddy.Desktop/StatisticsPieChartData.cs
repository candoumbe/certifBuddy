using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal sealed record StatisticsPieChartData(
    IReadOnlyList<StatisticsPieSlice> Slices,
    int Total)
{
    private static readonly Brush[] SliceBrushes =
    [
        new SolidColorBrush(Color.FromRgb(124, 92, 246)),
        new SolidColorBrush(Color.FromRgb(232, 143, 36)),
        new SolidColorBrush(Color.FromRgb(46, 160, 111))
    ];

    public static StatisticsPieChartData Create(
        PackageCardReviewDistribution distribution,
        string language)
    {
        ArgumentNullException.ThrowIfNull(distribution);
        if (distribution.Unseen < 0 || distribution.Due < 0 || distribution.Learned < 0)
        {
            throw new InvalidDataException("Un nombre de cartes ne peut pas être négatif.");
        }

        var culture = language switch
        {
            "fr" => CultureInfo.GetCultureInfo("fr-FR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => throw new ArgumentOutOfRangeException(nameof(language))
        };
        var categories = new[]
        {
            (LabelKey: "StatisticsUnseenCards", Count: distribution.Unseen),
            (LabelKey: "StatisticsDueCards", Count: distribution.Due),
            (LabelKey: "StatisticsLearnedCards", Count: distribution.Learned)
        };
        var slices = new List<StatisticsPieSlice>();
        var startAngle = -90d;
        foreach (var (category, index) in categories.Select((value, index) => (value, index)))
        {
            if (category.Count == 0)
            {
                continue;
            }

            var sweepAngle = category.Count / (double)distribution.Total * 360;
            var label = UiText.Get(category.LabelKey, language);
            var count = category.Count.ToString("N0", culture);
            var geometry = CreateWedge(startAngle, sweepAngle);
            slices.Add(new StatisticsPieSlice(
                label,
                category.Count,
                SliceBrushes[index],
                geometry,
                $"{label}: {count}"));
            startAngle += sweepAngle;
        }

        return new StatisticsPieChartData(slices, distribution.Total);
    }

    private static Geometry CreateWedge(double startAngle, double sweepAngle)
    {
        const double center = 50;
        const double radius = 48;
        var centerPoint = new Point(center, center);
        if (sweepAngle >= 360 - 0.001)
        {
            return new EllipseGeometry(centerPoint, radius, radius);
        }

        var startPoint = PointOnCircle(startAngle, center, radius);
        var endPoint = PointOnCircle(startAngle + sweepAngle, center, radius);
        var figure = new PathFigure
        {
            StartPoint = centerPoint,
            IsClosed = true,
            IsFilled = true
        };
        figure.Segments.Add(new LineSegment(startPoint, true));
        figure.Segments.Add(new ArcSegment(
            endPoint,
            new Size(radius, radius),
            0,
            sweepAngle > 180,
            SweepDirection.Clockwise,
            true));
        return new PathGeometry([figure]);
    }

    private static Point PointOnCircle(double angle, double center, double radius)
    {
        var radians = angle * Math.PI / 180;
        return new Point(
            center + (radius * Math.Cos(radians)),
            center + (radius * Math.Sin(radians)));
    }
}

internal sealed record StatisticsPieSlice(
    string Label,
    int Count,
    Brush Fill,
    Geometry Geometry,
    string AccessibleDescription);
