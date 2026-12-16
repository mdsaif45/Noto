using Windows.UI;

namespace Noto.Platform.Windows;

/// <summary>
/// The title bar of a window that keeps Windows' own (#386): it is drawn by DWM from Windows' app mode, not from the
/// page, so a Dark page under a Light Windows had a white caption. This tells DWM which mode the window is in and what
/// colour its caption is, so the caption is the page's own surface and its text and buttons are the right way round.
/// </summary>
public static class WindowChrome
{
    /// <summary>
    /// Draws the caption for a dark or light page, in <paramref name="caption"/> (the page's own background colour).
    /// In high contrast the caption goes back to the colours Windows picks. A refusal is ignored: an older Windows keeps
    /// its own caption, which is what it showed before.
    /// </summary>
    public static void Apply(WindowHandle window, bool dark, bool highContrast, Color caption)
    {
        ArgumentNullException.ThrowIfNull(window);

        Set(window, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, dark && !highContrast ? 1 : 0);
        Set(window, NativeMethods.DWMWA_CAPTION_COLOR, highContrast ? NativeMethods.DWMWA_COLOR_DEFAULT : ColorRef(caption));
    }

    /// <summary>A COLORREF: blue, green, red, one byte each, red lowest.</summary>
    internal static int ColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);

    private static void Set(WindowHandle window, int attribute, int value) =>
        _ = NativeMethods.DwmSetWindowAttribute(window.Hwnd, attribute, value, sizeof(int));
}
