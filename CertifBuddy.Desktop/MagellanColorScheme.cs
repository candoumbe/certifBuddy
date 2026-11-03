using System.Windows.Media;

namespace CertifBuddy.Desktop;

/// <summary>
/// Semantic colours of one Magellan colour scheme, transcribed from
/// <c>@magellan/design-tokens</c> (<c>tokens/color/light</c> and <c>tokens/color/dark</c>).
/// Brand colours that do not change between schemes stay in <see cref="MagellanPalette"/>.
/// </summary>
internal sealed class MagellanColorScheme
{
    private IReadOnlyDictionary<string, SolidColorBrush>? _resourceBrushes;

    public required bool IsDark { get; init; }

    // color.background / color.surface / color.content
    public required Color Canvas { get; init; }
    public required Color Surface { get; init; }
    public required Color NeutralSurface { get; init; }
    public required Color Border { get; init; }
    public required Color Track { get; init; }
    public required Color PrimaryText { get; init; }
    public required Color SecondaryText { get; init; }
    public required Color InverseSurface { get; init; }
    public required Color InverseText { get; init; }

    // color.action / color.focus / color.border / color.navigation
    public required Color ActionPrimary { get; init; }
    public required Color ActionPrimaryHover { get; init; }
    public required Color ActionPrimaryContrast { get; init; }
    public required Color ActionSecondary { get; init; }
    public required Color Focus { get; init; }
    public required Color FocusHalo { get; init; }
    public required Color ErrorHalo { get; init; }
    public required Color FieldBorder { get; init; }
    public required Color NavigationHoverSurface { get; init; }
    public required Color NavigationPressedSurface { get; init; }
    public required Color ControlBorder { get; init; }
    public required Color ControlBorderSubtle { get; init; }
    public required Color ControlBorderStrong { get; init; }
    public required Color PressedBackground { get; init; }
    public required Color DisabledSurface { get; init; }
    public required Color DisabledText { get; init; }
    public required Color DisabledBorder { get; init; }
    public required Color DisabledOptionBorder { get; init; }
    public required Color GhostDisabledText { get; init; }
    public required Color BorderSubtle { get; init; }
    public required Color BorderMuted { get; init; }
    public required Color BorderHairline { get; init; }

    // color.error / success / info / warning (main, surface, border) and color.feedback
    public required Color Error { get; init; }
    public required Color ErrorContrast { get; init; }
    public required Color ErrorSurface { get; init; }
    public required Color ErrorBorder { get; init; }
    public required Color ErrorDisabledSurface { get; init; }
    public required Color ErrorDisabledBorder { get; init; }
    public required Color ErrorDisabledText { get; init; }
    public required Color Success { get; init; }
    public required Color SuccessSurface { get; init; }
    public required Color SuccessBorder { get; init; }
    public required Color Info { get; init; }
    public required Color InfoSurface { get; init; }
    public required Color InfoBorder { get; init; }
    public required Color Warning { get; init; }
    public required Color WarningSurface { get; init; }
    public required Color WarningBorder { get; init; }
    public required Color WarningText { get; init; }

    // color.selection, Tag "selected" and data visualisation (color.chart)
    public required Color Selection { get; init; }
    public required Color SelectionSubtle { get; init; }
    public required Color TagSelectedSurface { get; init; }
    public required Color TagSelectedHoverSurface { get; init; }
    public required Color TagSelectedText { get; init; }
    public required Color ChartUnseen { get; init; }
    public required Color ChartSeries1 { get; init; }
    public required Color ChartGrid { get; init; }

    /// <summary>
    /// Activity heatmap scale, from "no review" to "most reviews" (CalendarHeatmap levels:
    /// background.gray, chart.5, chart.3, chart.2, chart.1).
    /// </summary>
    public required IReadOnlyList<Color> ActivityScale { get; init; }

    public static MagellanColorScheme Light { get; } = new()
    {
        IsDark = false,
        Canvas = Rgb(0xF6F8FB),
        Surface = Rgb(0xFFFFFF),
        NeutralSurface = Rgb(0xEEF3F8),
        Border = Rgb(0xD7DEEA),
        Track = Rgb(0xDBE2EC),
        PrimaryText = MagellanPalette.Midnight,
        SecondaryText = Rgb(0x657085),
        InverseSurface = MagellanPalette.Midnight,
        InverseText = Rgb(0xFFFFFF),
        ActionPrimary = MagellanPalette.Navy,
        ActionPrimaryHover = MagellanPalette.Midnight,
        ActionPrimaryContrast = Rgb(0xFFFFFF),
        ActionSecondary = MagellanPalette.Cobalt,
        Focus = MagellanPalette.Azure,
        FocusHalo = Rgba(74, 133, 246, 0.28),
        ErrorHalo = Rgba(173, 26, 72, 0.18),
        FieldBorder = Rgb(0x8792A6),
        NavigationHoverSurface = Midnight(0.08),
        NavigationPressedSurface = Midnight(0.14),
        ControlBorder = Midnight(0.20),
        ControlBorderSubtle = Midnight(0.32),
        ControlBorderStrong = Midnight(0.38),
        PressedBackground = Rgb(0xE3E9F2),
        DisabledSurface = Rgb(0xEEF3F8),
        DisabledText = Midnight(0.38),
        DisabledBorder = Midnight(0.06),
        DisabledOptionBorder = Midnight(0.12),
        GhostDisabledText = Midnight(0.32),
        BorderSubtle = Rgb(0xEEF3F8),
        BorderMuted = Midnight(0.11),
        BorderHairline = Midnight(0.12),
        Error = MagellanPalette.Garnet,
        ErrorContrast = Rgb(0xFFFFFF),
        ErrorSurface = Rgb(0xF8E5EB),
        ErrorBorder = Rgb(0xE9B6C6),
        ErrorDisabledSurface = Rgb(0xF5E7EC),
        ErrorDisabledBorder = Rgba(173, 26, 72, 0.10),
        ErrorDisabledText = Rgba(173, 26, 72, 0.42),
        Success = Rgb(0x0F7355),
        SuccessSurface = Rgb(0xE2F1EB),
        SuccessBorder = Rgb(0xB3D9CA),
        Info = MagellanPalette.Cobalt,
        InfoSurface = Rgb(0xE8ECFB),
        InfoBorder = Rgb(0xC3CDF1),
        Warning = MagellanPalette.Ochre,
        WarningSurface = Rgb(0xFDF1E3),
        WarningBorder = Rgb(0xF2CFA6),
        WarningText = Rgb(0x8A551F),
        Selection = MagellanPalette.SaffronLight,
        SelectionSubtle = Rgb(0xE8ECFB),
        TagSelectedSurface = MagellanPalette.Midnight,
        TagSelectedHoverSurface = MagellanPalette.Navy,
        TagSelectedText = Rgb(0xFFFFFF),
        ChartUnseen = MagellanPalette.Indigo,
        ChartSeries1 = MagellanPalette.Navy,
        ChartGrid = Rgb(0xEEF3F8),
        ActivityScale =
        [
            Rgb(0xEEF3F8),
            MagellanPalette.IndigoLight,
            MagellanPalette.Azure,
            MagellanPalette.Cobalt,
            MagellanPalette.Navy
        ]
    };

    public static MagellanColorScheme Dark { get; } = new()
    {
        IsDark = true,
        Canvas = Rgb(0x0A0B0D),
        Surface = Rgb(0x141518),
        NeutralSurface = Rgb(0x1A1A2E),
        Border = Rgb(0x32354A),
        Track = Rgb(0x3B4252),
        PrimaryText = Rgb(0xF0F0F0),
        SecondaryText = Rgb(0xA0A0A0),
        InverseSurface = MagellanPalette.Midnight,
        InverseText = Rgb(0xF0F0F0),
        ActionPrimary = Rgb(0x6F8CFF),
        ActionPrimaryHover = Rgb(0x8FA5FF),
        ActionPrimaryContrast = MagellanPalette.Midnight,
        ActionSecondary = Rgb(0xA8B6FF),
        Focus = Rgb(0x9BB4FF),
        FocusHalo = Rgba(155, 180, 255, 0.28),
        ErrorHalo = Rgba(234, 170, 190, 0.18),
        FieldBorder = Rgb(0x6B7487),
        NavigationHoverSurface = Rgba(240, 240, 240, 0.08),
        NavigationPressedSurface = Rgba(240, 240, 240, 0.14),
        ControlBorder = White(0.20),
        ControlBorderSubtle = White(0.32),
        ControlBorderStrong = White(0.38),
        PressedBackground = Rgb(0x242A35),
        DisabledSurface = White(0.10),
        DisabledText = White(0.38),
        DisabledBorder = White(0.06),
        DisabledOptionBorder = White(0.12),
        GhostDisabledText = White(0.32),
        BorderSubtle = Rgb(0x1A1A2E),
        BorderMuted = White(0.10),
        BorderHairline = White(0.12),
        Error = MagellanPalette.GarnetLight,
        ErrorContrast = MagellanPalette.Midnight,
        ErrorSurface = Rgb(0x2F1119),
        ErrorBorder = Rgb(0x5E2234),
        ErrorDisabledSurface = Rgba(234, 170, 190, 0.14),
        ErrorDisabledBorder = Rgba(234, 170, 190, 0.18),
        ErrorDisabledText = Rgba(234, 170, 190, 0.42),
        Success = Rgb(0x55C7A0),
        SuccessSurface = Rgb(0x11291F),
        SuccessBorder = Rgb(0x22513F),
        Info = MagellanPalette.Azure,
        InfoSurface = Rgb(0x1C2448),
        InfoBorder = Rgb(0x34407A),
        Warning = MagellanPalette.OchreLight,
        WarningSurface = Rgb(0x2E2210),
        WarningBorder = Rgb(0x5C4220),
        WarningText = MagellanPalette.OchreLight,
        Selection = MagellanPalette.Saffron,
        SelectionSubtle = Rgb(0x1F2547),
        TagSelectedSurface = Rgb(0x6F8CFF),
        TagSelectedHoverSurface = Rgb(0x8FA5FF),
        TagSelectedText = MagellanPalette.Midnight,
        ChartUnseen = MagellanPalette.IndigoLight,
        ChartSeries1 = Rgb(0xA8B6FF),
        ChartGrid = Rgb(0x24262C),
        ActivityScale =
        [
            Rgb(0x1A1A2E),
            Rgb(0x7D6BE0),
            MagellanPalette.Azure,
            Rgb(0x6F8CFF),
            Rgb(0xA8B6FF)
        ]
    };

    /// <summary>Brushes published as application resources, keyed by their XAML resource name.</summary>
    public IReadOnlyDictionary<string, SolidColorBrush> ResourceBrushes =>
        _resourceBrushes ??= CreateResourceBrushes();

    public SolidColorBrush SurfaceBrush => ResourceBrushes["SurfaceBrush"];
    public SolidColorBrush SecondaryTextBrush => ResourceBrushes["SecondaryTextBrush"];
    public SolidColorBrush ErrorBrush => ResourceBrushes["ErrorBrush"];
    public SolidColorBrush WarningBrush => ResourceBrushes["MagellanWarningBrush"];
    public SolidColorBrush SuccessBrush => ResourceBrushes["MagellanSuccessBrush"];
    public SolidColorBrush InfoBrush => ResourceBrushes["MagellanInfoBrush"];
    public SolidColorBrush ChartUnseenBrush => ResourceBrushes["MagellanChartUnseenBrush"];

    public IReadOnlyList<SolidColorBrush> ActivityScaleBrushes =>
        Enumerable.Range(0, ActivityScale.Count)
            .Select(level => ResourceBrushes[$"MagellanActivityLevel{level}Brush"])
            .ToArray();

    private Dictionary<string, SolidColorBrush> CreateResourceBrushes()
    {
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal)
        {
            ["PageBackgroundBrush"] = Canvas,
            ["MagellanCanvasBrush"] = Canvas,
            ["SurfaceBrush"] = Surface,
            ["MagellanSurfaceBrush"] = Surface,
            ["NeutralSurfaceBrush"] = NeutralSurface,
            ["MagellanNeutralSurfaceBrush"] = NeutralSurface,
            ["CardBorderBrush"] = Border,
            ["MagellanBorderBrush"] = Border,
            ["MagellanTrackBrush"] = Track,
            ["PrimaryTextBrush"] = PrimaryText,
            ["MagellanPrimaryTextBrush"] = PrimaryText,
            ["SecondaryTextBrush"] = SecondaryText,
            ["MagellanSecondaryTextBrush"] = SecondaryText,
            ["MagellanInverseSurfaceBrush"] = InverseSurface,
            ["MagellanInverseTextBrush"] = InverseText,
            ["AccentBrush"] = ActionPrimary,
            ["AccentHoverBrush"] = ActionPrimaryHover,
            ["AccentPressedBrush"] = ActionPrimaryHover,
            ["AccentContrastBrush"] = ActionPrimaryContrast,
            ["MagellanActionSecondaryBrush"] = ActionSecondary,
            ["MagellanFocusBrush"] = Focus,
            ["MagellanFocusHaloBrush"] = FocusHalo,
            ["MagellanErrorHaloBrush"] = ErrorHalo,
            ["MagellanFieldBorderBrush"] = FieldBorder,
            ["MagellanNavigationHoverSurfaceBrush"] = NavigationHoverSurface,
            ["MagellanNavigationPressedSurfaceBrush"] = NavigationPressedSurface,
            ["ControlBorderBrush"] = ControlBorder,
            ["MagellanControlBorderBrush"] = ControlBorder,
            ["MagellanControlBorderSubtleBrush"] = ControlBorderSubtle,
            ["MagellanControlBorderStrongBrush"] = ControlBorderStrong,
            ["MagellanPressedBackgroundBrush"] = PressedBackground,
            ["MagellanDisabledSurfaceBrush"] = DisabledSurface,
            ["MagellanDisabledTextBrush"] = DisabledText,
            ["MagellanDisabledBorderBrush"] = DisabledBorder,
            ["MagellanDisabledOptionBorderBrush"] = DisabledOptionBorder,
            ["MagellanGhostDisabledTextBrush"] = GhostDisabledText,
            ["MagellanBorderSubtleBrush"] = BorderSubtle,
            ["MagellanBorderMutedBrush"] = BorderMuted,
            ["MagellanBorderHairlineBrush"] = BorderHairline,
            ["ErrorBrush"] = Error,
            ["MagellanErrorBrush"] = Error,
            ["ErrorContrastBrush"] = ErrorContrast,
            ["ErrorSurfaceBrush"] = ErrorSurface,
            ["MagellanErrorSurfaceBrush"] = ErrorSurface,
            ["MagellanErrorBorderBrush"] = ErrorBorder,
            ["MagellanErrorDisabledSurfaceBrush"] = ErrorDisabledSurface,
            ["MagellanErrorDisabledBorderBrush"] = ErrorDisabledBorder,
            ["MagellanErrorDisabledTextBrush"] = ErrorDisabledText,
            ["MagellanSuccessBrush"] = Success,
            ["MagellanSuccessSurfaceBrush"] = SuccessSurface,
            ["MagellanSuccessBorderBrush"] = SuccessBorder,
            ["MagellanInfoBrush"] = Info,
            ["MagellanInfoSurfaceBrush"] = InfoSurface,
            ["MagellanInfoBorderBrush"] = InfoBorder,
            ["MagellanWarningBrush"] = Warning,
            ["MagellanWarningSurfaceBrush"] = WarningSurface,
            ["MagellanWarningBorderBrush"] = WarningBorder,
            ["MagellanWarningTextBrush"] = WarningText,
            ["MagellanSelectionBrush"] = Selection,
            ["MagellanSelectionSubtleBrush"] = SelectionSubtle,
            ["MagellanTagSelectedSurfaceBrush"] = TagSelectedSurface,
            ["MagellanTagSelectedHoverSurfaceBrush"] = TagSelectedHoverSurface,
            ["MagellanTagSelectedTextBrush"] = TagSelectedText,
            ["MagellanChartUnseenBrush"] = ChartUnseen,
            ["MagellanChartSeries1Brush"] = ChartSeries1,
            ["MagellanChartGridBrush"] = ChartGrid,
            ["ReviewPackageSelectedBrush"] = SuccessSurface,
            ["ReviewHardSurfaceBrush"] = WarningSurface,
            ["ReviewHardTextBrush"] = WarningText,
            ["ReviewGoodSurfaceBrush"] = SuccessSurface,
            ["ReviewGoodTextBrush"] = Success,
            ["ReviewEasySurfaceBrush"] = InfoSurface,
            ["ReviewEasyTextBrush"] = Info
        };
        for (var level = 0; level < ActivityScale.Count; level++)
        {
            colors[$"MagellanActivityLevel{level}Brush"] = ActivityScale[level];
        }

        return colors.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                var brush = new SolidColorBrush(pair.Value);
                brush.Freeze();
                return brush;
            },
            StringComparer.Ordinal);
    }

    private static Color Rgb(int hex) =>
        Color.FromRgb((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    private static Color Rgba(byte red, byte green, byte blue, double alpha) =>
        Color.FromArgb((byte)Math.Round(alpha * 255), red, green, blue);

    private static Color Midnight(double alpha) => Rgba(0, 0, 56, alpha);

    private static Color White(double alpha) => Rgba(255, 255, 255, alpha);
}
