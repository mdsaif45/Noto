namespace Noto.Platform.Windows;

/// <summary>
/// The shell's <c>QUERY_USER_NOTIFICATION_STATE</c> values, with Windows' own numbers
/// (<c>SHQueryUserNotificationState</c>, shellapi.h).
/// </summary>
public enum UserNotificationState
{
    /// <summary>The user is away (screen saver, locked, session switched).</summary>
    NotPresent = 1,

    /// <summary>A full-screen application, borderless or exclusive, or Presentation Settings.</summary>
    Busy = 2,

    /// <summary>An exclusive-mode Direct3D application is running full-screen.</summary>
    RunningD3DFullScreen = 3,

    /// <summary>Presentation mode.</summary>
    PresentationMode = 4,

    /// <summary>Notifications may be shown.</summary>
    AcceptsNotifications = 5,

    /// <summary>Quiet time.</summary>
    QuietTime = 6,

    /// <summary>A Windows Store app is full-screen.</summary>
    App = 7,
}

/// <summary>
/// Whether a workspace show request may take activation (ADR-007, "Over an exclusive full-screen application", #287):
/// everywhere but over an exclusive Direct3D full-screen application, which Noto cannot be shown over and which leaves
/// exclusive mode when it loses the foreground.
/// </summary>
/// <remarks>
/// Only <see cref="UserNotificationState.RunningD3DFullScreen"/> says no. <see cref="UserNotificationState.Busy"/> is
/// not used: it also means borderless full-screen and Presentation Settings, where Noto shows. A query that failed
/// (<c>null</c>) or returned a value this build does not know is "may show".
/// </remarks>
public static class ExclusiveFullScreen
{
    /// <summary>Whether Noto may take activation for a show request, given the shell's state (<c>null</c>: the query failed).</summary>
    public static bool MayTakeActivation(UserNotificationState? state) => state != UserNotificationState.RunningD3DFullScreen;
}
