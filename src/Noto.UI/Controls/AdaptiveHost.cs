using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Noto.UI.Layout;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace Noto.UI.Controls;

/// <summary>
/// Measures a surface and says how it is laid out (docs/architecture/responsive-ui-plan.md, section 2). It is the only place
/// in Noto that turns a width into a layout (ResponsiveGuardTests): a component inside it asks <see cref="Of"/>, and a
/// surface that is a <see cref="UserControl"/> with the host as its content is put in the visual states Compact, Regular or
/// Wide, and Tall or Short, declared on the host. Changing class never makes its content again.
/// </summary>
/// <remarks>
/// The states are set from here because a <c>StateTrigger</c> is not: measured in the gallery, one declared below a surface's
/// own root is never made. Nor do visual states work directly under a <c>Window</c>, which listens to
/// <see cref="LayoutChanged"/> instead. Its size is the room
/// it is given, never what its content wishes for, so content that is too wide cannot make its own surface look wide.
/// </remarks>
public sealed partial class AdaptiveHost : ContentControl
{
    public static readonly DependencyProperty LayoutClassProperty =
        DependencyProperty.Register(nameof(LayoutClass), typeof(LayoutClass), typeof(AdaptiveHost), new PropertyMetadata(LayoutClass.Regular));

    public static readonly DependencyProperty IsShortProperty =
        DependencyProperty.Register(nameof(IsShort), typeof(bool), typeof(AdaptiveHost), new PropertyMetadata(false));

    public static readonly DependencyProperty WideFromProperty =
        DependencyProperty.Register(nameof(WideFrom), typeof(double), typeof(AdaptiveHost), new PropertyMetadata(LayoutRules.WideFrom));

    private readonly UISettings _settings = new();
    private bool _measured;

    public AdaptiveHost()
    {
        IsTabStop = false;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        SizeChanged += (_, e) => Classify(e.NewSize);
        Loaded += (_, _) =>
        {
            _settings.TextScaleFactorChanged += OnTextScaleChanged;
            Classify(new Size(ActualWidth, ActualHeight));
        };
        Unloaded += (_, _) => _settings.TextScaleFactorChanged -= OnTextScaleChanged;
    }

    /// <summary>The class, <see cref="IsShort"/> or <see cref="PaneWidth"/> changed.</summary>
    public event EventHandler? LayoutChanged;

    /// <summary>How this surface is laid out now.</summary>
    public LayoutClass LayoutClass => (LayoutClass)GetValue(LayoutClassProperty);

    /// <summary>Whether the surface is too low for optional space.</summary>
    public bool IsShort => (bool)GetValue(IsShortProperty);

    /// <summary>How wide the pane beside the content is, while this surface is wide.</summary>
    public double PaneWidth { get; private set; } = LayoutRules.Pane;

    /// <summary>The effective width from which this surface has room for two panes; Settings, whose controls are wide, says a larger one.</summary>
    public double WideFrom
    {
        get => (double)GetValue(WideFromProperty);
        set => SetValue(WideFromProperty, value);
    }

    /// <summary>The nearest host <paramref name="element"/> is in, or null outside one.</summary>
    public static AdaptiveHost? Of(DependencyObject element)
    {
        for (DependencyObject? at = VisualTreeHelper.GetParent(element); at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is AdaptiveHost host)
            {
                return host;
            }
        }

        return null;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Size wished = base.MeasureOverride(availableSize);
        return new Size(Math.Min(wished.Width, availableSize.Width), Math.Min(wished.Height, availableSize.Height));
    }

    private void OnTextScaleChanged(UISettings sender, object args) =>
        DispatcherQueue.TryEnqueue(() => Classify(new Size(ActualWidth, ActualHeight)));

    private void Classify(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        double scale = _settings.TextScaleFactor;
        LayoutClass width = LayoutRules.WidthClass(size.Width, scale, _measured ? LayoutClass : null, WideFrom);
        bool isShort = LayoutRules.IsShort(size.Height, scale, _measured ? IsShort : null);
        double pane = width == LayoutClass.Wide ? LayoutRules.PaneWidth(size.Width, scale, _measured && LayoutClass == LayoutClass.Wide ? PaneWidth : null) : PaneWidth;
        bool changed = !_measured || width != LayoutClass || isShort != IsShort || Math.Abs(pane - PaneWidth) > 0.01;
        _measured = true;

        if (changed)
        {
            SetValue(LayoutClassProperty, width);
            SetValue(IsShortProperty, isShort);
            PaneWidth = pane;

            if (VisualTreeHelper.GetParent(this) is UserControl surface)
            {
                _ = VisualStateManager.GoToState(surface, width.ToString(), useTransitions: false);
                _ = VisualStateManager.GoToState(surface, isShort ? "Short" : "Tall", useTransitions: false);
            }

            LayoutChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
