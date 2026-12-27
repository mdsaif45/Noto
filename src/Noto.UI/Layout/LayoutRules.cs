namespace Noto.UI.Layout;

/// <summary>How a surface is laid out, by its own width: the one vocabulary for "small" and "large" in Noto.</summary>
public enum LayoutClass
{
    /// <summary>One column, fewer header actions; what does not fit goes to More.</summary>
    Compact,

    /// <summary>One column, the full header: the default drawer.</summary>
    Regular,

    /// <summary>Room for two panes.</summary>
    Wide,
}

/// <summary>
/// The rule that turns a surface's size into its <see cref="LayoutClass"/> (docs/architecture/responsive-ui-plan.md,
/// section 2). Pure, so it is unit tested without a window; <c>AdaptiveHost</c> is the only caller in the UI.
/// </summary>
public static class LayoutRules
{
    /// <summary>The effective width from which a surface is <see cref="LayoutClass.Regular"/>.</summary>
    public const double RegularFrom = 320;

    /// <summary>The effective width from which a surface is <see cref="LayoutClass.Wide"/>.</summary>
    public const double WideFrom = 560;

    /// <summary>The effective width of a wide surface from which its pane is <see cref="WidePane"/>.</summary>
    public const double WidePaneFrom = 800;

    /// <summary>The pane beside a wide surface's content.</summary>
    public const double Pane = 184;

    /// <summary>The same pane where there is room to spare.</summary>
    public const double WidePane = 224;

    /// <summary>A surface lower than this is short: it drops optional space.</summary>
    public const double ShortBelow = 480;

    /// <summary>How far past a boundary a size must go before the class changes, so dragging an edge does not flicker.</summary>
    public const double Margin = 16;

    /// <summary>
    /// The class of a surface <paramref name="width"/> wide. The width is divided by the Windows text size, so large text is
    /// laid out as if in a narrower surface. <paramref name="current"/> is the class it has now, or null for the first time;
    /// <paramref name="wideFrom"/> is where this surface has room for two panes, which one with wide controls has later.
    /// </summary>
    public static LayoutClass WidthClass(double width, double textScale, LayoutClass? current = null, double wideFrom = WideFrom)
    {
        double effective = Effective(width, textScale);
        return effective >= Boundary(wideFrom, current is null ? null : current == LayoutClass.Wide) ? LayoutClass.Wide
            : effective >= Boundary(RegularFrom, current is null ? null : current != LayoutClass.Compact) ? LayoutClass.Regular
            : LayoutClass.Compact;
    }

    /// <summary>
    /// How wide the pane is in a wide surface <paramref name="width"/> wide. It grows with the Windows text size, as the words
    /// in it do. <paramref name="current"/> is its width now, or null for the first time.
    /// </summary>
    public static double PaneWidth(double width, double textScale, double? current = null)
    {
        double scale = Math.Max(1, textScale);
        bool? roomy = current is null ? null : current > Pane * scale;
        return (Effective(width, textScale) >= Boundary(WidePaneFrom, roomy) ? WidePane : Pane) * scale;
    }

    /// <summary>Whether a surface <paramref name="height"/> high is short. <paramref name="current"/> is what it is now, or null for the first time.</summary>
    public static bool IsShort(double height, double textScale, bool? current = null) =>
        Effective(height, textScale) < Boundary(ShortBelow, current is null ? null : !current);

    /// <summary>Windows' text size only enlarges (1 to 2.25); anything else is read as 1.</summary>
    private static double Effective(double size, double textScale) => textScale > 1 ? size / textScale : size;

    /// <summary>The boundary as seen from the side the surface is on now: further away from it by <see cref="Margin"/>.</summary>
    private static double Boundary(double at, bool? above) => above switch { null => at, true => at - Margin, false => at + Margin };
}
