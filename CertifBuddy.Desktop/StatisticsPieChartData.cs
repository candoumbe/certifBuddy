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
    public static StatisticsPieChartData Create(
        PackageCardReviewDistribution distribution,
        string language,
        MagellanColorScheme? scheme = null)
    {
        ArgumentNullException.ThrowIfNull(distribution);
        scheme ??= MagellanTheme.Current;
        var sliceBrushes = CategoryBrushes(scheme);
        int[] counts =
        [
            distribution.Unseen, distribution.Level0, distribution.Level1, distribution.Level2,
            distribution.Level3, distribution.Level4, distribution.Level5OrAbove
        ];
        if (counts.Any(count => count < 0))
        {
            throw new InvalidDataException("Un nombre de cartes ne peut pas être négatif.");
        }

        var culture = language switch
        {
            "fr" => CultureInfo.GetCultureInfo("fr-FR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => throw new ArgumentOutOfRangeException(nameof(language))
        };
        var slices = new List<StatisticsPieSlice>();
        var startAngle = -90d;
        for (var index = 0; index < counts.Length; index++)
        {
            var categoryCount = counts[index];
            if (categoryCount == 0)
            {
                continue;
            }

            var sweepAngle = categoryCount / (double)distribution.Total * 360;
            var label = index == 0
                ? UiText.Get("StatisticsUnseenCards", language)
                : UiText.Format(
                    "StatisticsCardLevel",
                    language,
                    index == counts.Length - 1 ? "5+" : (index - 1).ToString(CultureInfo.InvariantCulture));
            var count = categoryCount.ToString("N0", culture);
            var percentage = (categoryCount * 100m / distribution.Total).ToString("0.#", culture)
                + (language == "fr" ? " %" : "%");
            var geometry = CreateWedge(startAngle, sweepAngle);
            slices.Add(new StatisticsPieSlice(
                label,
                categoryCount,
                sliceBrushes[index],
                geometry,
                $"{label}: {count} ({percentage})"));
            startAngle += sweepAngle;
        }

        return new StatisticsPieChartData(slices, distribution.Total);
    }

    internal static IReadOnlyList<Brush> CategoryBrushes(MagellanColorScheme scheme) =>
    [
        scheme.ChartUnseenBrush, scheme.ErrorBrush, scheme.WarningBrush,
        scheme.ResourceBrushes["AccentHoverBrush"], scheme.InfoBrush,
        scheme.ResourceBrushes["AccentBrush"], scheme.SuccessBrush
    ];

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
