namespace Noto.Platform.Windows;

/// <summary>
/// Whether the application's scroll bars are drawn (#335): like Sticky Notes' bar, they are hidden while the window is
/// not the active window and are back when it is. Kept apart from the compositor so the rule is tested without a window.
/// </summary>
public static class ScrollBarAutoHide
{
    /// <summary>
    /// The opacity a bar has: fully drawn (1) while the window is active, hidden (0) while it is not. In high contrast a
    /// bar is never hidden: the user's own colours, always opaque, are the contract there.
    /// </summary>
    public static float TargetOpacity(bool windowActive, bool highContrast) => windowActive || highContrast ? 1f : 0f;
}
