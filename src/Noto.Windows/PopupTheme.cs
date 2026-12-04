using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Noto;

/// <summary>
/// The one place every popup Noto opens takes Noto's theme (#327, ADR-011 Popups).
/// </summary>
/// <remarks>
/// <para>
/// The window's content is pinned Dark (F2) and the user's theme is set one level down, on the drawer
/// (<c>App.ApplyTheme</c>). A <see cref="MenuFlyout"/> or <see cref="Flyout"/> shown at an element is drawn in that
/// element's theme (Invoke-Visual case 14), but the editor's right-click menu, the framework's
/// <see cref="TextCommandBarFlyout"/>, was drawn in the window content's: a dark grey menu over a light card.
/// </para>
/// <para>
/// So when a flyout has opened, its presenter, the open popup that holds it, is given the theme of the element it was
/// shown at, which is the drawer's. The theme, not the note's colour: Windows' own menus are neutral over a coloured
/// card. Only flyout presenters are set: a popup declared in XAML (the format bar) already follows its tree, and an
/// explicit theme on it would stop it following a theme change while it is open. High contrast keeps the user's palette:
/// its brushes are the system colours in each theme's dictionary, whatever theme is requested.
/// </para>
/// <para>
/// Every flyout Noto builds in code, and the editor's, goes through <see cref="Themed{T}"/> (a guard test reads the
/// source for it), so a new menu cannot be drawn in the wrong theme by forgetting it.
/// </para>
/// </remarks>
internal static class PopupTheme
{
    /// <summary>
    /// The flyout takes the theme of the element it is shown at each time it opens. Safe to call again on the same
    /// flyout: the built-in text menu is one instance shared by every editor.
    /// </summary>
    internal static T Themed<T>(this T flyout)
        where T : FlyoutBase
    {
        flyout.Opened -= OnOpened;
        flyout.Opened += OnOpened;
        return flyout;
    }

    private static void OnOpened(object? sender, object e)
    {
        if (sender is not FlyoutBase { Target: { XamlRoot: { } root } target })
        {
            return;
        }

        ElementTheme theme = target.ActualTheme;
        int themed = 0;

        foreach (FrameworkElement child in VisualTreeHelper.GetOpenPopupsForXamlRoot(root)
            .Select(popup => popup.Child)
            .OfType<FrameworkElement>()
            .Where(element => element is FlyoutPresenter or MenuFlyoutPresenter or CommandBar))
        {
            child.RequestedTheme = theme;
            themed++;
        }

        Trace.WriteLine($"Noto.Popup theme={theme} flyout={sender.GetType().Name} themed={themed}");
    }
}
