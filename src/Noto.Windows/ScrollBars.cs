using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Noto;

/// <summary>
/// The design system's scroll bar on every bar the application draws (#328, ADR-011), set by key.
/// </summary>
/// <remarks>
/// <para>
/// <c>Noto.UI</c> declares the bar as <c>NotoScrollBarStyle</c> and also as the implicit style for <c>ScrollBar</c>. The
/// implicit one is meant to reach the bars a ScrollViewer or ListView creates inside its own template, but the owner
/// still saw the framework's bar on the note stack and Settings (2026-12-02), and how a bar inside a framework template
/// resolves an implicit style, against the framework's own unkeyed <c>ScrollBar</c> style in the dictionaries
/// <c>XamlControlsResources</c> merges, is not something this code can prove. So nothing relies on it: a surface sets
/// <see cref="ThemedProperty"/> on its root, and every <see cref="ScrollBar"/> under it is given
/// <c>NotoScrollBarStyle</c> directly, which is a local value and wins over any implicit style.
/// </para>
/// <para>
/// A scroller's bars are made by its template, which is applied by a layout pass, so the root is walked when it loads and
/// again on its layout passes until a bar has been found (at most <see cref="MaxPasses"/>). Setting the style is
/// idempotent: a bar that already has it is left alone. The editor's own scroller and the pop-ups of menus are not under
/// a surface's root and are handed to <see cref="Apply"/>, <see cref="Watch"/> and <see cref="ApplyToOpenPopups"/> where they appear.
/// </para>
/// </remarks>
public static class ScrollBars
{
    /// <summary>The key of the design system's scroll bar style (Noto.UI/Styles/ScrollBar.xaml).</summary>
    internal const string StyleKey = "NotoScrollBarStyle";

    // A template is applied by the first layout pass or the next; this is the cap for a root that never gets a bar.
    private const int MaxPasses = 20;

    /// <summary>Set on a surface's root (a page, a list): every scroll bar under it takes the design system's style.</summary>
    public static readonly DependencyProperty ThemedProperty =
        DependencyProperty.RegisterAttached("Themed", typeof(bool), typeof(ScrollBars), new PropertyMetadata(false, OnThemedChanged));

    public static bool GetThemed(DependencyObject element) => (bool)element.GetValue(ThemedProperty);

    public static void SetThemed(DependencyObject element, bool value) => element.SetValue(ThemedProperty, value);

    private static void OnThemedChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement root || e.NewValue is not true)
        {
            return;
        }

        if (root.IsLoaded)
        {
            Follow(root);
        }
        else
        {
            root.Loaded += OnRootLoaded;
        }
    }

    private static void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        var root = (FrameworkElement)sender;
        root.Loaded -= OnRootLoaded;
        Follow(root);
    }

    private static void Follow(FrameworkElement root)
    {
        Apply(root);

        int passes = 0;
        void OnLayout(object? sender, object e)
        {
            if (Apply(root) > 0 || ++passes >= MaxPasses)
            {
                root.LayoutUpdated -= OnLayout;
            }
        }

        root.LayoutUpdated += OnLayout;
    }

    /// <summary>
    /// Gives every scroll bar under <paramref name="root"/> (itself included) the design system's style when it does not
    /// have it; returns how many bars there are. Idempotent.
    /// </summary>
    internal static int Apply(DependencyObject root) =>
        Application.Current.Resources.TryGetValue(StyleKey, out object? found) && found is Style style ? Walk(root, style) : 0;

    private static int Walk(DependencyObject node, Style style)
    {
        if (node is ScrollBar bar)
        {
            if (!ReferenceEquals(bar.Style, style))
            {
                bar.Style = style;
            }

            return 1;
        }

        if (node is ComboBox list)
        {
            // Its drop-down is a pop-up of its own, with a scroller when the list is long.
            list.DropDownOpened -= OnDropDownOpened;
            list.DropDownOpened += OnDropDownOpened;
        }

        int bars = 0;
        for (int i = 0, count = VisualTreeHelper.GetChildrenCount(node); i < count; i++)
        {
            bars += Walk(VisualTreeHelper.GetChild(node, i), style);
        }

        return bars;
    }

    /// <summary>
    /// A menu that can grow taller than the window scrolls in its own pop-up, which is not under any surface's root: its
    /// bars are given the style when it opens, and when one of its sub-menus is asked for (the pointer on it, focus, a tap).
    /// </summary>
    internal static void Watch(MenuFlyout menu)
    {
        menu.Opened += (sender, _) => ApplyToOpenPopups((sender as FlyoutBase)?.Target);
        menu.Opening += (sender, _) =>
        {
            foreach (MenuFlyoutItemBase item in menu.Items)
            {
                if (item is MenuFlyoutSubItem sub)
                {
                    sub.PointerEntered -= OnSubItemAsked;
                    sub.PointerEntered += OnSubItemAsked;
                    sub.GotFocus -= OnSubItemAsked;
                    sub.GotFocus += OnSubItemAsked;
                    sub.Tapped -= OnSubItemAsked;
                    sub.Tapped += OnSubItemAsked;
                }
            }
        };
    }

    private static void OnDropDownOpened(object? sender, object e) => ApplyToOpenPopups((FrameworkElement)sender!);

    private static void OnSubItemAsked(object sender, RoutedEventArgs e) => ApplyToOpenPopups((FrameworkElement)sender, delayed: true);

    // The pop-up's presenter is made and its template applied after the event: once now, once when the queue is idle,
    // and (a sub-menu opens after a hover delay) once more after a short wait.
    internal static void ApplyToOpenPopups(FrameworkElement? owner, bool delayed = false)
    {
        if (owner?.XamlRoot is not { } root)
        {
            return;
        }

        void Pass()
        {
            foreach (Popup popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(root))
            {
                if (popup.Child is { } child)
                {
                    Apply(child);
                }
            }
        }

        Pass();
        _ = owner.DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, Pass);

        if (delayed)
        {
            DispatcherQueueTimer timer = owner.DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(400);
            timer.IsRepeating = false;
            timer.Tick += (sender, _) =>
            {
                sender.Stop();
                Pass();
            };
            timer.Start();
        }
    }
}
