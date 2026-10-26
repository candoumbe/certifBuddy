using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace CertifBuddy.Desktop;

internal sealed class StatisticsTimelineLineChart : FrameworkElement
{
    private const double LeftMargin = 46;
    private const double RightMargin = 12;
    private const double TopMargin = 14;
    private const double BottomMargin = 42;

    public static readonly DependencyProperty PeriodsProperty =
        DependencyProperty.Register(
            nameof(Periods),
            typeof(IReadOnlyList<StatisticsTimelineChartPeriod>),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineBrushProperty =
        DependencyProperty.Register(
            nameof(LineBrush),
            typeof(Brush),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(Brushes.RoyalBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridBrushProperty =
        DependencyProperty.Register(
            nameof(GridBrush),
            typeof(Brush),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelBrushProperty =
        DependencyProperty.Register(
            nameof(LabelBrush),
            typeof(Brush),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<StatisticsTimelineChartPeriod>? Periods
    {
        get => (IReadOnlyList<StatisticsTimelineChartPeriod>?)GetValue(PeriodsProperty);
        set => SetValue(PeriodsProperty, value);
    }

    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public Brush LabelBrush
    {
        get => (Brush)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width, 232);

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var periods = Periods;
        if (periods is not { Count: > 0 })
        {
            return;
        }

        var plotWidth = Math.Max(0, ActualWidth - LeftMargin - RightMargin);
        var plotHeight = Math.Max(0, ActualHeight - TopMargin - BottomMargin);
        if (plotWidth <= 0 || plotHeight <= 0)
        {
            return;
        }

        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
        var maximum = Math.Max(1, periods.Max(period => period.AxisMaximum));
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var labelTypeface = new Typeface(
            new FontFamily("Segoe UI"),
            FontStyles.Normal,
            FontWeights.Normal,
            FontStretches.Normal);
        var gridPen = new Pen(GridBrush, 0.7);
        var linePen = new Pen(LineBrush, 2.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        var left = LeftMargin;
        var right = left + plotWidth;
        var top = TopMargin;
        var bottom = top + plotHeight;

        for (var tick = 0; tick <= 4; tick++)
        {
            var y = top + plotHeight * tick / 4;
            drawingContext.DrawLine(gridPen, new Point(left, y), new Point(right, y));
            var value = maximum * (4 - tick) / 4d;
            var label = CreateText(
                value.ToString("0.#", CultureInfo.CurrentCulture),
                labelTypeface,
                dpi);
            drawingContext.DrawText(label, new Point(left - label.Width - 8, y - label.Height / 2));
        }

        var points = periods.Select((period, index) =>
        {
            var x = periods.Count == 1
                ? left + plotWidth / 2
                : left + plotWidth * index / (periods.Count - 1);
            var y = bottom - plotHeight * period.Presented / maximum;
            return new Point(x, y);
        }).ToArray();

        if (points.Length > 1)
        {
            var fillGeometry = new StreamGeometry();
            using (var context = fillGeometry.Open())
            {
                context.BeginFigure(new Point(points[0].X, bottom), true, true);
                context.LineTo(points[0], true, false);
                for (var index = 1; index < points.Length; index++)
                {
                    context.LineTo(points[index], true, false);
                }

                context.LineTo(new Point(points[^1].X, bottom), true, false);
            }

            fillGeometry.Freeze();
            drawingContext.PushOpacity(0.12);
            drawingContext.DrawGeometry(LineBrush, null, fillGeometry);
            drawingContext.Pop();
        }

        var lineGeometry = new StreamGeometry();
        using (var context = lineGeometry.Open())
        {
            context.BeginFigure(points[0], false, false);
            for (var index = 1; index < points.Length; index++)
            {
                var previous = index > 1 ? points[index - 2] : points[0];
                var current = points[index - 1];
                var next = points[index];
                var following = index < points.Length - 1
                    ? points[index + 1]
                    : points[^1];
                var controlPointOne = new Point(
                    current.X + (next.X - previous.X) / 6,
                    current.Y + (next.Y - previous.Y) / 6);
                var controlPointTwo = new Point(
                    next.X - (following.X - current.X) / 6,
                    next.Y - (following.Y - current.Y) / 6);
                context.BezierTo(controlPointOne, controlPointTwo, next, true, true);
            }
        }

        lineGeometry.Freeze();
        drawingContext.DrawGeometry(null, linePen, lineGeometry);
        foreach (var point in points)
        {
            drawingContext.DrawEllipse(Brushes.White, null, point, 4.5, 4.5);
            drawingContext.DrawEllipse(LineBrush, null, point, 3, 3);
        }

        DrawPeriodLabels(drawingContext, periods, labelTypeface, dpi, left, plotWidth, bottom);
        drawingContext.Pop();
    }

    private void DrawPeriodLabels(
        DrawingContext drawingContext,
        IReadOnlyList<StatisticsTimelineChartPeriod> periods,
        Typeface typeface,
        double pixelsPerDip,
        double left,
        double plotWidth,
        double bottom)
    {
        var labelCount = Math.Min(periods.Count, Math.Clamp((int)(plotWidth / 95), 2, 6));
        if (periods.Count == 1)
        {
            labelCount = 1;
        }

        var indexes = Enumerable.Range(0, labelCount)
            .Select(index => labelCount == 1
                ? 0
                : (int)Math.Round(index * (periods.Count - 1d) / (labelCount - 1)))
            .Distinct();
        foreach (var index in indexes)
        {
            var pointX = periods.Count == 1
                ? left + plotWidth / 2
                : left + plotWidth * index / (periods.Count - 1);
            var text = CreateText(periods[index].PeriodLabel, typeface, pixelsPerDip);
            var x = Math.Clamp(
                pointX - text.Width / 2,
                left,
                Math.Max(left, left + plotWidth - text.Width));
            drawingContext.DrawText(text, new Point(x, bottom + 9));
        }
    }

    private FormattedText CreateText(string text, Typeface typeface, double pixelsPerDip) =>
        new(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            11,
            LabelBrush,
            pixelsPerDip);
}
