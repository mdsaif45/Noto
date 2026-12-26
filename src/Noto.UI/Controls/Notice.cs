using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>What a <see cref="Notice"/> says.</summary>
public enum NoticeSeverity
{
    /// <summary>A result, said quietly and announced politely.</summary>
    Info,

    /// <summary>Something failed: the danger colour, an icon that does not depend on it, and announced at once.</summary>
    Error,
}

/// <summary>
/// A line that says what happened. Its text is its accessible name, never a fixed label, and each new text is announced:
/// WinUI does not do that by itself when a text changes (measured, #161).
/// </summary>
public sealed partial class Notice : Control
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(Notice), new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty SeverityProperty =
        DependencyProperty.Register(nameof(Severity), typeof(NoticeSeverity), typeof(Notice), new PropertyMetadata(NoticeSeverity.Info, (sender, _) => ((Notice)sender).ApplySeverity()));

    public Notice()
    {
        IsTabStop = false;
        ApplySeverity();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public NoticeSeverity Severity
    {
        get => (NoticeSeverity)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        ApplySeverity();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new NoticeAutomationPeer(this);

    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var notice = (Notice)sender;

        if (notice.Text.Length > 0)
        {
            (FrameworkElementAutomationPeer.FromElement(notice) ?? FrameworkElementAutomationPeer.CreatePeerForElement(notice))?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private void ApplySeverity()
    {
        bool error = Severity == NoticeSeverity.Error;
        AutomationProperties.SetLiveSetting(this, error ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
        _ = VisualStateManager.GoToState(this, error ? "Error" : "Info", useTransitions: false);
    }
}

/// <summary>A notice is one piece of text to assistive technology: its message, with no parts inside it.</summary>
public sealed partial class NoticeAutomationPeer(Notice owner) : FrameworkElementAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

    protected override string GetClassNameCore() => nameof(Notice);

    protected override string GetNameCore() => ((Notice)Owner).Text;

    protected override IList<AutomationPeer>? GetChildrenCore() => null;
}
