using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Noto.UI.Controls;

/// <summary>
/// What just happened, with one button that takes it back: "Note moved to the Recycle Bin", Undo. Over the foot of the
/// surface it is about, for a few seconds.
/// </summary>
/// <remarks>
/// It never takes focus, and it stays while the pointer moves on it or focus is in it, so it is not taken from someone who
/// is using it. What it offers must be possible another way too, since it goes. It says nothing to a screen reader by
/// itself: the surface announces what happened, once.
/// </remarks>
public sealed partial class Toast : Control
{
    /// <summary>How long it stays.</summary>
    public static readonly TimeSpan Stay = TimeSpan.FromSeconds(8);

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(Toast), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ActionLabelProperty =
        DependencyProperty.Register(nameof(ActionLabel), typeof(string), typeof(Toast), new PropertyMetadata(string.Empty));

    private readonly DispatcherTimer _timer = new() { Interval = Stay };
    private Button? _action;
    private bool _pointerMoved;

    public Toast()
    {
        IsTabStop = false;
        Visibility = Visibility.Collapsed;
        _timer.Tick += (_, _) => GoWhenUnused();
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Its button was pressed.</summary>
    public event RoutedEventHandler? ActionClick;

    /// <summary>It was shown, or it went: <see cref="IsOpen"/> says which.</summary>
    public event EventHandler? OpenChanged;

    /// <summary>What happened.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>What the button does.</summary>
    public string ActionLabel
    {
        get => (string)GetValue(ActionLabelProperty);
        set => SetValue(ActionLabelProperty, value);
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    /// <summary>Shows it for <see cref="Stay"/>, from now when it is there already.</summary>
    public void Open()
    {
        _timer.Stop();
        _timer.Start();
        SetOpen(true);
    }

    public void Close()
    {
        _timer.Stop();
        SetOpen(false);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        if (_action is not null)
        {
            _action.Click -= OnActionClick;
        }

        _action = GetTemplateChild("Action") as Button;

        if (_action is not null)
        {
            _action.Click += OnActionClick;
        }
    }

    // Not that the pointer is over it: shown under a resting pointer it is told of the pointer entering and, when that moves
    // away, not of it leaving (measured, Invoke-Wide.ps1 case 12), and it would stay for good.
    protected override void OnPointerMoved(PointerRoutedEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointerMoved = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ToastAutomationPeer(this);

    private void OnActionClick(object sender, RoutedEventArgs e) => ActionClick?.Invoke(this, e);

    // The timer goes on ticking while it is in use, so it leaves two stays after it is let go of at the latest.
    private void GoWhenUnused()
    {
        bool used = _pointerMoved;
        _pointerMoved = false;

        if (!used && _action is not { FocusState: not FocusState.Unfocused })
        {
            Close();
        }
    }

    private void SetOpen(bool open)
    {
        if (open == IsOpen)
        {
            return;
        }

        Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _pointerMoved = false;
        OpenChanged?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>A group named for what happened, with its button inside it.</summary>
public sealed partial class ToastAutomationPeer(Toast owner) : FrameworkElementAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

    protected override string GetClassNameCore() => nameof(Toast);

    protected override string GetNameCore() => ((Toast)Owner).Text;
}
