using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Noto;

/// <summary>
/// The one way a menu is made in code: its theme, its scroll bar and its rows, so every menu in Noto is the same menu. The look
/// is the design system's (Noto.UI/Styles/Menus.xaml), and a row needs nothing to take it.
/// </summary>
/// <remarks>
/// Every row has an icon and, where there is one, its key. What deletes is <see cref="Danger"/>, and nothing else is red.
/// A list of names (folders) has the folder's icon on every row, so the names line up with the menu's own words.
/// </remarks>
internal static class NotoMenu
{
    /// <summary>An empty menu in Noto's theme, whose bar is Noto's when it is taller than the screen allows.</summary>
    /// <remarks>
    /// With no <paramref name="placement"/> none is set: a menu given <see cref="FlyoutPlacementMode.Auto"/> throws when it is
    /// shown (measured, WinUI 2.7.2: E_INVALIDARG, which ended Noto from a card's menu), though it is the enumeration's own value.
    /// </remarks>
    internal static MenuFlyout Create(FlyoutPlacementMode? placement = null)
    {
        var menu = new MenuFlyout().Themed();

        if (placement is { } where)
        {
            menu.Placement = where;
        }

        ScrollBars.Watch(menu);
        return menu;
    }

    /// <summary>A row that does something. <paramref name="keys"/> says its shortcut and runs nothing.</summary>
    internal static MenuFlyoutItem MenuItem(string text, string keys, Action action, bool enabled = true)
    {
        var item = new MenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = keys, IsEnabled = enabled };
        item.Click += (_, _) => action();
        return item;
    }

    internal static MenuFlyoutItem WithIcon(MenuFlyoutItem item, string glyph)
    {
        item.Icon = new FontIcon { Glyph = glyph };
        return item;
    }

    /// <summary>What deletes, now or into the Recycle Bin: red, with the bin.</summary>
    internal static MenuFlyoutItem Danger(MenuFlyoutItem item)
    {
        item.Style = (Style)Application.Current.Resources["MenuItemDangerStyle"];
        return WithIcon(item, UI.Controls.Icons.Delete);
    }

    /// <summary>A row that opens another menu.</summary>
    internal static MenuFlyoutSubItem SubMenu(string text, string glyph, IEnumerable<MenuFlyoutItemBase> items, bool enabled = true)
    {
        var sub = new MenuFlyoutSubItem { Text = text, Icon = new FontIcon { Glyph = glyph }, IsEnabled = enabled };

        foreach (MenuFlyoutItemBase item in items)
        {
            sub.Items.Add(item);
        }

        return sub;
    }

    /// <summary>A row that is on or off, ticked when on; <paramref name="help"/> says what it does, as its tooltip too.</summary>
    internal static ToggleMenuFlyoutItem Toggle(string text, string keys, string glyph, bool on, Action action, string? help = null)
    {
        var item = new ToggleMenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = keys, IsChecked = on, Icon = new FontIcon { Glyph = glyph } };

        if (help is not null)
        {
            AutomationProperties.SetHelpText(item, help);
            ToolTipService.SetToolTip(item, help);
        }

        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>One choice of several, ticked when it is the one. Those of one <paramref name="group"/> are together.</summary>
    internal static RadioMenuFlyoutItem Choice(string text, string group, bool on, Action action, string keys = "")
    {
        var item = new RadioMenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = keys, GroupName = group, IsChecked = on };
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>A note's colour as a row's icon: a disc, or a ring for none (<paramref name="state"/> as a card's).</summary>
    internal static FontIcon Swatch(string state) => new() { Style = (Style)Application.Current.Resources[$"MenuSwatch{state}Style"] };
}
