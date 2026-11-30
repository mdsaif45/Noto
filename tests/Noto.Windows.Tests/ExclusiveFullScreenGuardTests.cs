using System.Text.RegularExpressions;
using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// How a show request is held back over an exclusive full-screen application (#287, ADR-007), checked in the source:
/// the one place it is decided, which requests it touches, and that the shell is read once per request and no name is
/// ever traced. What a real exclusive game does is the owner's validation (ADR-007's procedure); nothing here creates one.
/// </summary>
public sealed class ExclusiveFullScreenGuardTests
{
    private static readonly string Coordinator = Code(File.ReadAllText(SourcePath("src", "Noto.Windows", "WindowCoordinator.cs")));
    private static readonly string Wrapper = Code(File.ReadAllText(SourcePath("src", "Noto.Platform.Windows", "UserNotification.cs")));
    private static readonly string Native = File.ReadAllText(SourcePath("src", "Noto.Platform.Windows", "NativeMethods.cs"));

    [Fact]
    public void The_coordinator_drops_a_show_after_deciding_it_and_before_carrying_it_out()
    {
        Assert.Matches(
            @"WorkspaceToggle\.Decide\([\s\S]*?\);\s*if \(DroppedOverExclusiveFullScreen\(request, action\)\)\s*\{\s*action = WorkspaceAction\.None;\s*\}[\s\S]*Noto\.Workspace request=\{request\} action=\{action\}",
            Coordinator);
    }

    [Fact]
    public void Only_a_toggle_or_launch_that_brings_the_workspace_forward_is_judged()
    {
        Assert.Matches(
            @"if \(request is not \(WorkspaceRequest\.Toggle or WorkspaceRequest\.Launch\) \|\| !WorkspaceToggle\.BringsForward\(action\)\)\s*\{\s*return false;\s*\}",
            Coordinator);
    }

    [Fact]
    public void The_shell_is_read_once_per_judged_request_and_only_here()
    {
        Assert.Equal(1, Regex.Count(Coordinator, @"UserNotification\.Query\(\)"));

        string app = Code(File.ReadAllText(SourcePath("src", "Noto.Windows", "App.xaml.cs")));
        Assert.DoesNotContain("UserNotification", app, StringComparison.Ordinal);
        Assert.DoesNotContain("Timer", Wrapper, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_exclusive_full_screen_is_named_and_Busy_is_not_used()
    {
        Assert.Contains("ExclusiveFullScreen.MayTakeActivation(state)", Coordinator, StringComparison.Ordinal);
        Assert.DoesNotContain("Busy", Coordinator, StringComparison.Ordinal);
        Assert.DoesNotContain("Busy", Wrapper, StringComparison.Ordinal);
    }

    [Fact]
    public void The_trace_is_the_state_and_never_an_application()
    {
        Assert.Contains("Noto.Workspace fullscreen={(mayShow ? \"may-show\" : \"exclusive\")} state={(state?.ToString() ?? \"failed\")}", Coordinator, StringComparison.Ordinal);
        Assert.DoesNotContain("GetForegroundWindow", Wrapper, StringComparison.Ordinal);
        Assert.DoesNotContain("Process", Wrapper, StringComparison.Ordinal);
    }

    [Fact]
    public void One_import_and_a_failed_call_is_not_exclusive()
    {
        Assert.Equal(1, Regex.Count(Native, @"SHQueryUserNotificationState"));
        Assert.Matches(@"\[LibraryImport\(""shell32\.dll""\)\]\s*internal static partial int SHQueryUserNotificationState\(out int pquns\);", Native);
        Assert.Contains("== Ok ? (UserNotificationState)state : null", Wrapper, StringComparison.Ordinal);
    }

    [Fact]
    public void The_real_query_answers_without_throwing()
    {
        // Whatever this machine is doing; a headless runner may answer anything, or fail, and both are fine.
        _ = UserNotification.Query();
    }

    private static string Code(string source) => Regex.Replace(source, @"//.*", string.Empty);

    private static string SourcePath(params string[] parts)
    {
        string relative = Path.Join(parts);

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Join(directory.FullName, relative);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate {relative} by walking up from {AppContext.BaseDirectory}");
    }
}
