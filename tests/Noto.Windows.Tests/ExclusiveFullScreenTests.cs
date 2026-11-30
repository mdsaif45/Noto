using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>ADR-007 over an exclusive full-screen application (#287): only exclusive D3D full-screen drops a show request.</summary>
public sealed class ExclusiveFullScreenTests
{
    [Theory]
    [InlineData(UserNotificationState.NotPresent)]
    [InlineData(UserNotificationState.Busy)]                 // borderless full-screen, Presentation Settings: Noto shows
    [InlineData(UserNotificationState.PresentationMode)]
    [InlineData(UserNotificationState.AcceptsNotifications)]
    [InlineData(UserNotificationState.QuietTime)]
    [InlineData(UserNotificationState.App)]
    public void Every_state_but_exclusive_full_screen_may_take_activation(UserNotificationState state)
    {
        Assert.True(ExclusiveFullScreen.MayTakeActivation(state));
    }

    [Fact]
    public void Exclusive_D3D_full_screen_may_not()
    {
        Assert.False(ExclusiveFullScreen.MayTakeActivation(UserNotificationState.RunningD3DFullScreen));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void A_value_this_build_does_not_know_may(int raw)
    {
        Assert.True(ExclusiveFullScreen.MayTakeActivation((UserNotificationState)raw));
    }

    [Fact]
    public void A_failed_query_may()
    {
        Assert.True(ExclusiveFullScreen.MayTakeActivation(null));
    }

    [Fact]
    public void The_values_are_Windows_own()
    {
        // shellapi.h QUERY_USER_NOTIFICATION_STATE: the enum is read straight from the P/Invoke's out value.
        Assert.Equal(3, (int)UserNotificationState.RunningD3DFullScreen);
        Assert.Equal(2, (int)UserNotificationState.Busy);
        Assert.Equal(5, (int)UserNotificationState.AcceptsNotifications);
    }
}
