using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Noto.UI.Layout;
using Windows.Foundation;

namespace Noto.Gallery;

/// <summary>Every shared part, once, and what must be true of it at the size it has.</summary>
public sealed partial class GalleryPage : UserControl
{
    private int _pressed;

    public GalleryPage()
    {
        InitializeComponent();
        Host.LayoutChanged += (_, _) => Describe();
        Loaded += (_, _) => Describe();
        Quiet.Click += (_, _) => _pressed++;
    }

    /// <summary>What is wrong at this size, in words; empty when nothing is.</summary>
    internal IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        LayoutClass expected = LayoutRules.WidthClass(ActualWidth, new global::Windows.UI.ViewManagement.UISettings().TextScaleFactor);

        if (Host.LayoutClass != expected)
        {
            problems.Add($"the host is {Host.LayoutClass}, not {expected}");
        }

        if (StateProbe.Text != expected.ToString())
        {
            problems.Add($"the visual state is {StateProbe.Text}, not {expected}");
        }

        foreach (Control control in Descendants(this).OfType<Control>().Where(c => c is ButtonBase or ToggleSwitch or ComboBox && c.Visibility == Visibility.Visible))
        {
            // Inside everything it is in, not only the page: a part's own box cuts off what is wider than it.
            for (var at = VisualTreeHelper.GetParent(control) as FrameworkElement; at is not null; at = at == this ? null : VisualTreeHelper.GetParent(at) as FrameworkElement)
            {
                // A negative margin is room the control says it does not need: a switch's, after its track.
                double needed = Math.Max(0, control.ActualWidth + Math.Min(0, control.Margin.Right));
                Rect box = control.TransformToVisual(at).TransformBounds(new Rect(0, 0, needed, control.ActualHeight));

                if (box.Left < -0.5 || box.Right > at.ActualWidth + 0.5)
                {
                    problems.Add(string.Create(CultureInfo.InvariantCulture, $"{NameOf(control)} is cut off by a {at.GetType().Name}: {box.Left:0} to {box.Right:0} of {at.ActualWidth:0}"));
                    break;
                }
            }
        }

        // Every action of the bar is in the bar or in its More, and one in More still does what it does.
        Button[] actions = [Restore, Open, Purge, Quiet];
        Button[] hidden = [.. actions.Where(a => a.Visibility == Visibility.Collapsed)];
        Bar.MoreMenu.ShowAt(Bar);
        string[] listed = [.. Bar.MoreMenu.Items.OfType<MenuFlyoutItem>().Select(i => i.Text)];

        if (!listed.SequenceEqual(hidden.Select(a => (string)a.Content)))
        {
            problems.Add($"More holds [{string.Join(", ", listed)}], not [{string.Join(", ", hidden.Select(a => a.Content))}]");
        }

        if (hidden.Contains(Quiet) && Bar.MoreMenu.Items.OfType<MenuFlyoutItem>().LastOrDefault() is { } item)
        {
            int before = _pressed;
            new Microsoft.UI.Xaml.Automation.Peers.MenuFlyoutItemAutomationPeer(item).Invoke();
            problems.AddRange(_pressed == before + 1 ? [] : ["an action chosen in More did not run"]);
        }

        Bar.MoreMenu.Hide();
        return problems;
    }

    private void Describe() => ClassText.Text = string.Create(CultureInfo.InvariantCulture, $"{ActualWidth:0} wide: {Host.LayoutClass}{(Host.IsShort ? ", short" : string.Empty)}");

    private static string NameOf(Control control) =>
        AutomationProperties.GetName(control) is { Length: > 0 } name ? name : (control as ContentControl)?.Content as string ?? control.GetType().Name;

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (int i = 0, count = VisualTreeHelper.GetChildrenCount(node); i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(node, i);
            yield return child;

            foreach (DependencyObject below in Descendants(child))
            {
                yield return below;
            }
        }
    }
}
