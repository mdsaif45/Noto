using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>One key of a <see cref="KeyCaps"/>.</summary>
public sealed partial class KeyCap : ContentControl
{
    public KeyCap() => IsTabStop = false;

    internal KeyCapLook Look { get; init; }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _ = VisualStateManager.GoToState(this, Look.ToString(), useTransitions: false);
    }
}
