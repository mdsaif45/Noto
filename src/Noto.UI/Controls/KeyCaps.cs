using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>What a shortcut's keys say about it.</summary>
public enum KeyCapLook
{
    /// <summary>The shortcut works now.</summary>
    Active,

    /// <summary>The shortcut is turned off: the keys it would have.</summary>
    Idle,

    /// <summary>The keys are always these: nothing to press or change.</summary>
    Fixed,
}

/// <summary>A shortcut drawn as its keys, one cap for each. A screen reader hears it as one text, <c>Ctrl+N</c>.</summary>
public sealed partial class KeyCaps : StackPanel
{
    public static readonly DependencyProperty KeysProperty =
        DependencyProperty.Register(nameof(Keys), typeof(string), typeof(KeyCaps), new PropertyMetadata(string.Empty, (sender, _) => ((KeyCaps)sender).Draw()));

    public static readonly DependencyProperty LookProperty =
        DependencyProperty.Register(nameof(Look), typeof(KeyCapLook), typeof(KeyCaps), new PropertyMetadata(KeyCapLook.Active, (sender, _) => ((KeyCaps)sender).Draw()));

    /// <summary>The keys as they are read, joined by plus signs.</summary>
    public string Keys
    {
        get => (string)GetValue(KeysProperty);
        set => SetValue(KeysProperty, value);
    }

    public KeyCapLook Look
    {
        get => (KeyCapLook)GetValue(LookProperty);
        set => SetValue(LookProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new KeyCapsPeer(this);

    private void Draw()
    {
        Children.Clear();

        foreach (string key in Keys.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            Children.Add(new KeyCap { Content = key, Look = Look });
        }
    }

    private sealed partial class KeyCapsPeer(KeyCaps owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetNameCore() => ((KeyCaps)Owner).Keys;

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override IList<AutomationPeer> GetChildrenCore() => [];
    }
}
