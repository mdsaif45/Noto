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
    private static readonly string App = Code(File.ReadAllText(SourcePath("src", "Noto.Windows", "App.xaml.cs")));
    private static readonly string Wrapper = Code(File.ReadAllText(SourcePath("src", "Noto.Platform.Windows", "UserNotification.cs")));
    private static readonly string Native = File.ReadAllText(SourcePath("src", "Noto.Platform.Windows", "NativeMethods.cs"));

    [Fact]
    public void The_coordinator_drops_a_show_after_deciding_it_and_before_carrying_it_out()
    {
        Assert.Matches(
            @"WorkspaceToggle\.Decide\([\s\S]*?\);\s*bool dropped = DroppedOverExclusiveFullScreen\(request, action\);\s*if \(dropped\)\s*\{\s*action = WorkspaceAction\.None;\s*\}[\s\S]*Noto\.Workspace request=\{request\} action=\{action\}",
            Coordinator);
    }

    [Fact]
    public void The_coordinator_tells_the_caller_a_show_was_dropped_and_the_trace_still_says_None()
    {
        // The trace is what the harness reads (ShowHide case 22: action=None); the result is what a caller reads (#304).
        Assert.Matches(
            @"Noto\.Workspace request=\{request\} action=\{action\}\{detail\}""\);\s*if \(action == WorkspaceAction\.None\)\s*\{\s*return dropped \? WorkspaceAction\.Dropped : action;\s*\}",
            Coordinator);
    }

    [Fact]
    public void A_shortcut_that_needs_the_window_does_its_work_only_when_the_show_was_not_dropped()
    {
        // New note (F17), New note from clipboard (F18), Search (F21): ADR-007 says nothing happens, so no note is made
        // and Search is not opened while Noto stays hidden (#304).
        string show = Body(App, "ShowForShortcut");
        Assert.Contains("_coordinator.OnActivationRequested(WorkspaceRequest.Launch, messageTime) != WorkspaceAction.Dropped", show, StringComparison.Ordinal);
        Assert.Contains("dropped=fullscreen", show, StringComparison.Ordinal);

        string pressed = Body(App, "OnHotkeyPressed");
        Assert.Matches(@"if \(ShowForShortcut\(action, messageTime\)\)\s*\{\s*_main\?\.OpenSearchFromShortcut\(\);", pressed);
        Assert.Matches(@"if \(ShowForShortcut\(action, messageTime\)\)\s*\{\s*_main\?\.NewNoteFromGlobalShortcut\(fromClipboard: action == GlobalAction\.NoteFromClipboard\);", pressed);
    }

    [Fact]
    public void A_second_launch_runs_no_request_when_the_show_was_dropped_and_keeps_none_for_later()
    {
        // ADR-022: nothing happens out of sight. The queue is emptied, so the requests do not run at the next show.
        Assert.Matches(
            @"while \(_automation\.TryDequeue\(out AutomationRequest\? automation\)\)\s*\{\s*if \(action == WorkspaceAction\.Dropped\)\s*\{[\s\S]*?continue;\s*\}\s*_main\?\.RunAutomation\(automation\);",
            Body(App, "RunPendingLaunch"));
    }

    [Fact]
    public void A_tray_choice_that_works_in_the_window_does_nothing_when_the_show_was_dropped()
    {
        Assert.Contains("private WorkspaceAction ActivateFromTray(int requestTime, string source)", App, StringComparison.Ordinal);
        Assert.Matches(@"action=\{action\}""\);\s*return action;", Body(App, "ActivateFromTray"));

        string command = Body(App, "OnTrayCommand");
        Assert.Matches(@"if \(ActivateFromTray\(Environment\.TickCount, ""clipboard note""\) != WorkspaceAction\.Dropped\)\s*\{\s*_main\?\.NewNoteFromGlobalShortcut\(fromClipboard: true\);", command);

        // Settings is a window of its own (#386): the tray opens it, and the open itself is dropped over an exclusive
        // full-screen application, through the coordinator's one read of the shell.
        Assert.Matches(@"case TrayCommand\.Settings:\s*[^\n]*\n\s*OpenSettingsWindow\(\);", command);
        Assert.Matches(@"if \(!WindowCoordinator\.MayTakeActivation\(\)\)\s*\{\s*Trace\.WriteLine\([^\n]*dropped=fullscreen[^\n]*\s*return;", Body(App, "OpenSettingsWindow"));
    }

    [Fact]
    public void Files_dropped_on_the_Open_Bar_are_not_imported_when_the_show_was_dropped()
    {
        Assert.Matches(@"if \(files\.Count > 0 && action != WorkspaceAction\.Dropped\)\s*\{\s*_main\?\.ImportDroppedOnBar\(files\);", Body(App, "OpenFromBar"));
    }

    [Fact]
    public void No_launch_result_is_thrown_away_and_every_follow_up_that_needs_the_window_has_one_guarded_place()
    {
        // Every launch's result is read; only the toggle (the hotkey) and a dismissal have nothing to follow up. A new
        // follow-up after a launch must read it, or add itself here on purpose.
        Assert.DoesNotMatch(@"_ = _coordinator\??\.OnActivationRequested\(WorkspaceRequest\.Launch", App);

        Assert.Equal(1, Regex.Count(App, Regex.Escape("_main?.OpenSearchFromShortcut();")));
        Assert.Equal(2, Regex.Count(App, Regex.Escape("_main?.NewNoteFromGlobalShortcut(")));
        Assert.Equal(1, Regex.Count(App, Regex.Escape("_main?.RunAutomation(automation);")));
        Assert.Equal(1, Regex.Count(App, Regex.Escape("_main?.ImportDroppedOnBar(files);")));
        Assert.Equal(0, Regex.Count(App, Regex.Escape("_main?.OpenSettings(")));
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

    private static string Body(string source, string method)
    {
        Match start = Regex.Match(source, $@"\b(?:void|bool|WorkspaceAction) {method}\(");
        Assert.True(start.Success, method);
        int depth = 0;

        for (int i = source.IndexOf('{', start.Index); i < source.Length; i++)
        {
            depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;

            if (depth == 0)
            {
                return source[start.Index..(i + 1)];
            }
        }

        throw new InvalidOperationException(method);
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
