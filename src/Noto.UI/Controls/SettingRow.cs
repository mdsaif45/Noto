using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Noto.UI.Layout;

namespace Noto.UI.Controls;

/// <summary>
/// One setting: its name, what it does, and its control (its content). In a wide surface the control is at the right; in a
/// narrower one it goes under the text, unless it is small enough to stay (<see cref="KeepsSide"/>, a switch).
/// </summary>
public sealed partial class SettingRow : ContentControl
{
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(nameof(Header), typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty =
        DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty, (sender, _) => ((SettingRow)sender).ApplyStates()));

    public static readonly DependencyProperty NotesProperty =
        DependencyProperty.Register(nameof(Notes), typeof(UIElement), typeof(SettingRow), new PropertyMetadata(null, (sender, _) => ((SettingRow)sender).PlaceParts()));

    public static readonly DependencyProperty KeepsSideProperty =
        DependencyProperty.Register(nameof(KeepsSide), typeof(bool), typeof(SettingRow), new PropertyMetadata(false, (sender, _) => ((SettingRow)sender).ApplyStates()));

    public static readonly DependencyProperty BesideProperty =
        DependencyProperty.Register(nameof(Beside), typeof(UIElement), typeof(SettingRow), new PropertyMetadata(null, (sender, _) => ((SettingRow)sender).PlaceParts()));

    private AdaptiveHost? _host;
    private Border? _notesHost;
    private Border? _besideHost;
    private bool _first;

    public SettingRow()
    {
        IsTabStop = false;
        Loaded += (_, _) =>
        {
            _host = AdaptiveHost.Of(this);

            if (_host is not null)
            {
                _host.LayoutChanged += OnLayoutChanged;
            }

            ApplyStates();
        };
        Unloaded += (_, _) =>
        {
            if (_host is not null)
            {
                _host.LayoutChanged -= OnLayoutChanged;
                _host = null;
            }
        };
        IsEnabledChanged += (_, _) => ApplyStates();
    }

    public string Header
    {
        get => (string)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>What else is said under the name: text that changes (a path, a result), or a button about this setting.</summary>
    public UIElement? Notes
    {
        get => (UIElement?)GetValue(NotesProperty);
        set => SetValue(NotesProperty, value);
    }

    /// <summary>
    /// A second control, before the first: a shortcut's keys before its switch. Under the name where there is no room for both.
    /// The row's <see cref="Notes"/> then go under everything, so neither moves when they appear.
    /// </summary>
    public UIElement? Beside
    {
        get => (UIElement?)GetValue(BesideProperty);
        set => SetValue(BesideProperty, value);
    }

    /// <summary>The control stays at the right in every width: a switch.</summary>
    public bool KeepsSide
    {
        get => (bool)GetValue(KeepsSideProperty);
        set => SetValue(KeepsSideProperty, value);
    }

    /// <summary>The first row of a group draws no divider above it. Set by <see cref="SettingsGroup"/>.</summary>
    internal bool IsFirst
    {
        get => _first;
        set
        {
            _first = value;
            ApplyStates();
        }
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        PlaceParts();
        ApplyStates();
    }

    private void PlaceParts()
    {
        // An element is in one place at a time: out of the last part it was in before it goes into another.
        Fill(_notesHost, null);
        Fill(_besideHost, null);

        _notesHost = GetTemplateChild(Beside is null ? "NotesHost" : "NotesBelowHost") as Border;
        _besideHost = GetTemplateChild("BesideHost") as Border;

        Fill(_notesHost, Notes);
        Fill(_besideHost, Beside);

        static void Fill(Border? host, UIElement? part)
        {
            if (host is not null)
            {
                host.Child = part;
            }
        }
    }

    /// <summary>
    /// Under its text a choice is as wide as the row, never wider: at the side it has a least width of its own, which the
    /// narrowest drawer has no room for. A button there starts where the text does. At the side both are as their style says.
    /// </summary>
    private void PlaceControl(bool side)
    {
        if (Content is not (Button or ComboBox or SegmentedChoice))
        {
            return;
        }

        var control = (Control)Content;

        if (side)
        {
            control.ClearValue(HorizontalAlignmentProperty);
            control.ClearValue(MinWidthProperty);
        }
        else
        {
            control.HorizontalAlignment = control is ComboBox ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            control.MinWidth = 0;
        }
    }

    private void OnLayoutChanged(object? sender, EventArgs e) => ApplyStates();

    private void ApplyStates()
    {
        bool side = KeepsSide || _host is null || _host.LayoutClass == LayoutClass.Wide;
        _ = VisualStateManager.GoToState(this, side ? "Side" : "Under", useTransitions: false);
        PlaceControl(side);
        _ = VisualStateManager.GoToState(this, Beside is null ? "NoBeside" : _host is null || _host.LayoutClass == LayoutClass.Wide ? "BesideAtSide" : "BesideUnder", useTransitions: false);
        _ = VisualStateManager.GoToState(this, _first ? "First" : "Following", useTransitions: false);
        _ = VisualStateManager.GoToState(this, string.IsNullOrEmpty(Header) ? "NoHeader" : "WithHeader", useTransitions: false);
        _ = VisualStateManager.GoToState(this, string.IsNullOrEmpty(Description) ? "NoDescription" : "WithDescription", useTransitions: false);
        _ = VisualStateManager.GoToState(this, IsEnabled ? "Enabled" : "Disabled", useTransitions: false);
    }
}
