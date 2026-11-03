using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CertifBuddy.Core;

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

    public static readonly DependencyProperty UiLanguageProperty =
        DependencyProperty.Register(
            nameof(UiLanguage),
            typeof(string),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata("fr"));

    public static readonly DependencyProperty LevelPeriodsProperty =
        DependencyProperty.Register(
            nameof(LevelPeriods), typeof(IReadOnlyList<CardLevelTimelinePeriod>),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<CardLevelTimelinePeriod>? LevelPeriods
    {
        get => (IReadOnlyList<CardLevelTimelinePeriod>?)GetValue(LevelPeriodsProperty);
        set => SetValue(LevelPeriodsProperty, value);
    }

    public static readonly DependencyProperty LineBrushProperty =
        DependencyProperty.Register(
            nameof(LineBrush),
            typeof(Brush),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(MagellanColorScheme.Light.ResourceBrushes["MagellanChartSeries1Brush"], FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridBrushProperty =
        DependencyProperty.Register(
            nameof(GridBrush),
            typeof(Brush),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(MagellanColorScheme.Light.ResourceBrushes["MagellanChartGridBrush"], FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelBrushProperty =
        DependencyProperty.Register(
            nameof(LabelBrush),
            typeof(Brush),
            typeof(StatisticsTimelineLineChart),
            new FrameworkPropertyMetadata(MagellanColorScheme.Light.SecondaryTextBrush, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<StatisticsTimelineChartPeriod>? Periods
    {
        get => (IReadOnlyList<StatisticsTimelineChartPeriod>?)GetValue(PeriodsProperty);
        set => SetValue(PeriodsProperty, value);
    }

    public string UiLanguage
    {
        get => (string)GetValue(UiLanguageProperty);
        set => SetValue(UiLanguageProperty, value);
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

    private System.Windows.Controls.ToolTip? _hoverToolTip;

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
    {
        // The chart is drawn without a background, so empty areas must still receive mouse events.
        var point = hitTestParameters.HitPoint;
        return point.X >= 0 && point.Y >= 0 && point.X <= ActualWidth && point.Y <= ActualHeight
            ? new PointHitTestResult(this, point)
            : base.HitTestCore(hitTestParameters);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var position = e.GetPosition(this);
        var text = GetTooltipText(position);
        if (text is null)
        {
            CloseHoverToolTip();
            return;
        }

        _hoverToolTip ??= new System.Windows.Controls.ToolTip
        {
            PlacementTarget = this,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Relative
        };
        _hoverToolTip.Content = text;
        _hoverToolTip.HorizontalOffset = position.X + 14;
        _hoverToolTip.VerticalOffset = position.Y + 18;
        _hoverToolTip.IsOpen = true;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        CloseHoverToolTip();
        base.OnMouseLeave(e);
    }

    private void CloseHoverToolTip()
    {
        if (_hoverToolTip is not null)
        {
            _hoverToolTip.IsOpen = false;
        }
    }

    internal string? GetTooltipText(Point position)
    {
        var periods = Periods;
        if (periods is not { Count: > 0 })
        {
            return null;
        }

        var width = Math.Max(0, ActualWidth - LeftMargin - RightMargin);
        var height = Math.Max(0, ActualHeight - TopMargin - BottomMargin);
        var left = LeftMargin;
        var top = TopMargin;
        if (width <= 0 || height <= 0
            || position.X < left || position.X > left + width
            || position.Y < top || position.Y > top + height)
        {
            return null;
        }

        var index = periods.Count == 1
            ? 0
            : (int)Math.Round((position.X - left) / width * (periods.Count - 1));
        if (LevelPeriods is not { Count: > 0 } levelPeriods)
        {
            return periods[index].AccessibleDescription;
        }

        var distribution = levelPeriods[index].Distribution;
        var culture = UiLanguage switch
        {
            "fr" => CultureInfo.GetCultureInfo("fr-FR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => throw new ArgumentOutOfRangeException(nameof(UiLanguage))
        };
        int[] counts =
        [
            distribution.Unseen,
            distribution.Level0,
            distribution.Level1,
            distribution.Level2,
            distribution.Level3,
            distribution.Level4,
            distribution.Level5OrAbove
        ];
        var lines = new List<string> { periods[index].PeriodLabel };
        for (var category = 0; category < counts.Length; category++)
        {
            var label = category == 0
                ? UiText.Get("StatisticsUnseenCards", UiLanguage)
                : UiText.Format(
                    "StatisticsCardLevel",
                    UiLanguage,
                    category == counts.Length - 1 ? "5+" : (category - 1).ToString(CultureInfo.InvariantCulture));
            lines.Add($"{label}: {counts[category].ToString("N0", culture)}");
        }

        return string.Join(Environment.NewLine, lines);
    }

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
            new FontFamily("pack://application:,,,/CertifBuddy.Desktop;component/Assets/Fonts/#Inter"),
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

        if (LevelPeriods is { Count: > 0 } levelPeriods)
        {
            DrawStackedLevels(drawingContext, levelPeriods, left, bottom, plotWidth, plotHeight, maximum);
            DrawPeriodLabels(drawingContext, periods, labelTypeface, dpi, left, plotWidth, bottom);
            drawingContext.Pop();
            return;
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
                context.LineTo(points[index], true, false);
            }
        }

        lineGeometry.Freeze();
        drawingContext.DrawGeometry(null, linePen, lineGeometry);
        foreach (var point in points)
        {
            drawingContext.DrawEllipse(MagellanTheme.Current.SurfaceBrush, null, point, 4.5, 4.5);
            drawingContext.DrawEllipse(LineBrush, null, point, 3, 3);
        }

        DrawPeriodLabels(drawingContext, periods, labelTypeface, dpi, left, plotWidth, bottom);
        drawingContext.Pop();
    }

    private static void DrawStackedLevels(
        DrawingContext drawingContext, IReadOnlyList<CardLevelTimelinePeriod> periods,
        double left, double bottom, double width, double height, double maximum)
    {
        var cumulative = periods.Select(period => period.CumulativeCounts).ToArray();
        var brushes = StatisticsPieChartData.CategoryBrushes(MagellanTheme.Current);
        Point Position(int index, int category) => new(
            periods.Count == 1 ? left + width / 2 : left + width * index / (periods.Count - 1),
            bottom - height * (category < 0 ? 0 : cumulative[index][category]) / maximum);

        for (var category = 0; category < 7; category++)
        {
            var area = new StreamGeometry();
            using (var context = area.Open())
            {
                context.BeginFigure(Position(0, category - 1), true, true);
                for (var index = 0; index < periods.Count; index++)
                {
                    context.LineTo(Position(index, category), true, false);
                }

                for (var index = periods.Count - 1; index >= 0; index--)
                {
                    context.LineTo(Position(index, category - 1), true, false);
                }
            }

            area.Freeze();
            drawingContext.PushOpacity(0.35);
            drawingContext.DrawGeometry(brushes[category], null, area);
            drawingContext.Pop();
            var line = new StreamGeometry();
            using (var context = line.Open())
            {
                context.BeginFigure(Position(0, category), false, false);
                for (var index = 1; index < periods.Count; index++)
                {
                    context.LineTo(Position(index, category), true, false);
                }
            }

            line.Freeze();
            drawingContext.DrawGeometry(null, new Pen(brushes[category], 2), line);
            if (periods.Count == 1)
            {
                drawingContext.DrawEllipse(brushes[category], null, Position(0, category), 3, 3);
            }
        }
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
