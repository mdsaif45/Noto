using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Noto.Setup;

/// <summary>
/// The window's colours: Noto's own (Noto.UI/Themes/Colors.xaml) in the mode Windows' apps are in, or, in high contrast,
/// Windows'. They are read once: the window is there for a few seconds.
/// </summary>
internal static class Look
{
    public static void Apply(ResourceDictionary resources) => Apply(resources, SystemParameters.HighContrast, IsLight());

    public static void Apply(ResourceDictionary resources, bool highContrast, bool light)
    {
        if (highContrast)
        {
            resources["Surface"] = SystemColors.WindowBrush;
            resources["Ink"] = SystemColors.WindowTextBrush;
            resources["InkSecondary"] = SystemColors.WindowTextBrush;
            resources["Control"] = SystemColors.WindowBrush;
            resources["Track"] = SystemColors.GrayTextBrush;
            resources["Fill"] = SystemColors.HighlightBrush;
            resources["Action"] = SystemColors.HighlightBrush;
            resources["OnAction"] = SystemColors.HighlightTextBrush;
            resources["Edge"] = SystemColors.WindowTextBrush;
            resources["WindowEdge"] = SystemColors.WindowTextBrush;
            return;
        }

        resources["Surface"] = Brush(light ? 0xF5F3F7 : 0x17131D);
        resources["Ink"] = Brush(light ? 0x1C1723 : 0xF4F1F7);
        resources["InkSecondary"] = Brush(light ? 0x615A6D : 0xB5ADC1);
        resources["Control"] = Brush(light ? 0xE8E6EA : 0x35303D);
        resources["Track"] = Brush(light ? 0xE8E6EA : 0x35303D);
        resources["Fill"] = Sunrise();
        resources["Action"] = Brush(light ? 0x1C1723 : 0xF4F1F7);
        resources["OnAction"] = Brush(light ? 0xF5F3F7 : 0x17131D);
        resources["Edge"] = Brushes.Transparent;
        resources["WindowEdge"] = light ? Brushes.Transparent : Brush(0x342D3F);
    }

    private static bool IsLight() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not 0;

    private static LinearGradientBrush Sunrise()
    {
        // Left to right along the line; the logo's own runs corner to corner.
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        brush.GradientStops.Add(new GradientStop(Colour(0xFFB03B), 0));
        brush.GradientStops.Add(new GradientStop(Colour(0xFF6A4D), 0.5));
        brush.GradientStops.Add(new GradientStop(Colour(0xE83A6E), 1));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush Brush(int rgb)
    {
        var brush = new SolidColorBrush(Colour(rgb));
        brush.Freeze();
        return brush;
    }

    private static Color Colour(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
