using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Noto.UI.Layout;
using Windows.Foundation;

namespace Noto.UI.Controls;

/// <summary>
/// A row of buttons that is never cut off: the ones that do not fit are in its More menu, so every action is reachable at
/// any width and any text size. The lowest <see cref="PriorityProperty">priority</see> goes first.
/// </summary>
/// <remarks>
/// The bar shows and hides its buttons itself, so a surface turns one off with <c>IsEnabled</c>, not <c>Visibility</c>. A
/// button in More is the same button: choosing it there presses it, so there is one handler and one place it is enabled.
/// </remarks>
public sealed partial class ActionBar : Panel
{
    /// <summary>A button with a higher priority stays in the bar longer. 0 when not set.</summary>
    public static readonly DependencyProperty PriorityProperty =
        DependencyProperty.RegisterAttached("Priority", typeof(int), typeof(ActionBar), new PropertyMetadata(0));

    public static readonly DependencyProperty SpacingProperty =
        DependencyProperty.Register(nameof(Spacing), typeof(double), typeof(ActionBar), new PropertyMetadata(0d, (sender, _) => ((ActionBar)sender).InvalidateMeasure()));

    private readonly Button _more;
    private readonly HashSet<Button> _inMore = [];
    private readonly Dictionary<Button, double> _widths = [];

    public ActionBar()
    {
        _more = new Button
        {
            Style = (Style)Application.Current.Resources["IconButtonStyle"],
            Content = new FontIcon { Glyph = Icons.More, Style = (Style)Application.Current.Resources["IconStyle"] },
            Visibility = Visibility.Collapsed,
            Flyout = MoreMenu,
        };
        AutomationProperties.SetName(_more, "More");
        AutomationProperties.SetAutomationId(_more, "ActionBarMore");
        ToolTipService.SetToolTip(_more, "More");
        MoreMenu.Opening += (_, _) => FillMenu();
        Loaded += (_, _) => Fit(ActualWidth);
        SizeChanged += (_, e) => Fit(e.NewSize.Width);
    }

    /// <summary>The menu of what does not fit. A window gives it its theme.</summary>
    public MenuFlyout MoreMenu { get; } = new() { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.TopEdgeAlignedRight };

    /// <summary>The room between two buttons.</summary>
    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    private IEnumerable<Button> Actions => Children.OfType<Button>().Where(b => b != _more);

    public static int GetPriority(DependencyObject element) => (int)element.GetValue(PriorityProperty);

    public static void SetPriority(DependencyObject element, int value) => element.SetValue(PriorityProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = 0;
        double wished = 0;

        foreach (UIElement child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);

            // A button in More is not measured while it is hidden, so its last width is kept: it is what brings it back.
            if (child is Button button && button != _more && child.Visibility == Visibility.Visible)
            {
                _widths[button] = child.DesiredSize.Width;
            }
        }

        foreach (Button action in Actions.Where(a => WidthOf(a) > 0))
        {
            wished += WidthOf(action) + (wished > 0 ? Spacing : 0);
        }

        return new Size(Math.Min(wished, availableSize.Width), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;

        foreach (UIElement child in Children.Where(c => c.Visibility == Visibility.Visible))
        {
            child.Arrange(new Rect(x, 0, child.DesiredSize.Width, finalSize.Height));
            x += child.DesiredSize.Width + Spacing;
        }

        return finalSize;
    }

    private double WidthOf(Button action) => (action.Visibility == Visibility.Visible || _inMore.Contains(action)) && _widths.TryGetValue(action, out double width) ? width : 0;

    private void Fit(double width)
    {
        if (width <= 0)
        {
            return;
        }

        if (!Children.Contains(_more))
        {
            Children.Add(_more);
        }

        Button[] actions = [.. Actions];
        bool[] over = ActionFit.Overflowed([.. actions.Select(WidthOf)], [.. actions.Select(GetPriority)], Spacing, _more.Width, width);

        for (int i = 0; i < actions.Length; i++)
        {
            if (over[i] && _inMore.Add(actions[i]))
            {
                actions[i].Visibility = Visibility.Collapsed;
            }
            else if (!over[i] && _inMore.Remove(actions[i]))
            {
                actions[i].Visibility = Visibility.Visible;
            }
        }

        _more.Visibility = _inMore.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void FillMenu()
    {
        MoreMenu.Items.Clear();

        foreach (Button action in Actions.Where(_inMore.Contains))
        {
            var item = new MenuFlyoutItem
            {
                Text = action.Content as string ?? AutomationProperties.GetName(action),
                KeyboardAcceleratorTextOverride = AutomationProperties.GetAcceleratorKey(action),
                IsEnabled = action.IsEnabled,
            };
            if (action.Style == (Style)Application.Current.Resources["DestructiveButtonStyle"])
            {
                item.Style = (Style)Application.Current.Resources["MenuItemDangerStyle"];
            }

            AutomationProperties.SetName(item, AutomationProperties.GetName(action));
            item.Click += (_, _) => new ButtonAutomationPeer(action).Invoke();
            MoreMenu.Items.Add(item);
        }
    }
}
