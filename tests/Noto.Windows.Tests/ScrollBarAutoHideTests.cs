using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>The scroll bars are hidden while the window is not the active one, never in high contrast (#335).</summary>
public sealed class ScrollBarAutoHideTests
{
    [Theory]
    [InlineData(true, false, 1f)]
    [InlineData(false, false, 0f)]
    [InlineData(true, true, 1f)]
    [InlineData(false, true, 1f)]
    public void A_bar_is_drawn_while_the_window_is_active_and_always_in_high_contrast(bool active, bool highContrast, float expected) =>
        Assert.Equal(expected, ScrollBarAutoHide.TargetOpacity(active, highContrast));
}
