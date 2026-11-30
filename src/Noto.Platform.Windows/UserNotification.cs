namespace Noto.Platform.Windows;

/// <summary>
/// The shell's answer to "should an application interrupt the user now" (<c>SHQueryUserNotificationState</c>), read for
/// ADR-007's exclusive full-screen rule (#287).
/// </summary>
public static class UserNotification
{
    private const int Ok = 0;

    /// <summary>
    /// Reads the state once. Never polled: Windows sends no message when a full-screen application starts or stops.
    /// </summary>
    /// <returns>The state, or <c>null</c> when the query failed (not S_OK), which callers treat as "not exclusive".</returns>
    public static UserNotificationState? Query() =>
        NativeMethods.SHQueryUserNotificationState(out int state) == Ok ? (UserNotificationState)state : null;
}
