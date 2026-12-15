using System.Text.RegularExpressions;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// How the application wires the tray and its lifetime (#16 slice 7, ADR-014),
/// checked in its source.
/// </summary>
/// <remarks>
/// Like <see cref="WorkspaceDrawerGuardTests"/>: this project must not
/// reference <c>Noto.Windows</c>, so the wiring is read rather than loaded.
/// These pin what a runtime run can show only by luck or not at all: the icon
/// is an input surface whose every request goes to the coordinator or the one
/// close path; there is exactly one shutdown transition; the session's end
/// saves synchronously; and cleanup runs once, icon first.
/// </remarks>
public sealed class TrayLifetimeGuardTests
{
    private static readonly string App = File.ReadAllText(SourcePath("src", "Noto.Windows", "App.xaml.cs"));
    private static readonly string Tray = File.ReadAllText(SourcePath("src", "Noto.Platform.Windows", "TrayIcon.cs"));

    [Fact]
    public void A_tray_selection_is_a_launch_through_the_one_coordinator()
    {
        string activate = Body(App, "ActivateFromTray");

        Assert.Contains("_coordinator.OnActivationRequested(WorkspaceRequest.Launch, requestTime)", activate, StringComparison.Ordinal);
        Assert.DoesNotContain("WorkspaceRequest.Toggle", activate, StringComparison.Ordinal);
        Assert.Contains("ActivateFromTray(receivedAt,", Body(App, "OnTrayInvoked"), StringComparison.Ordinal);
        Assert.Contains("tray.Invoked += (_, e) => OnTrayInvoked(e.ReceivedAt);", Body(App, "StartTray"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_selection_time_is_read_locally_not_from_the_message()
    {
        Assert.DoesNotContain("GetMessageTime", Code(Tray), StringComparison.Ordinal);
        Assert.Contains("int receivedAt = Environment.TickCount;", Body(Tray, "OnCallback"), StringComparison.Ordinal);
    }

    [Fact]
    public void Each_menu_choice_takes_the_path_that_already_owns_it()
    {
        string command = Body(App, "OnTrayCommand");

        Assert.Matches(@"case TrayCommand\.Show:\s*ActivateFromTray\(", command);
        // Hide and Keep Noto open left the menu (2026-12-15); the dismissal and the pin have other owners.
        Assert.DoesNotContain("SetPinned", command, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"Pinned\s*=(?!=)", command);
        Assert.Matches(@"case TrayCommand\.Quit:\s*Quit\(\);", command);
        Assert.DoesNotContain("WindowActivation", command, StringComparison.Ordinal);
    }

    [Fact]
    public void Quit_is_the_close_alt_f4_makes()
    {
        string quit = Code(Body(App, "Quit"));

        Assert.Contains("WindowClose.Request(_windowHandle)", quit, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\bExit\(|\.Close\(\)|Destroy", quit);
        Assert.True(
            Index(quit, "WindowClose.Request(") < Index(quit, "if (!_closing)"),
            "A cancelled close is detected after the request, which runs Closing synchronously.");
    }

    [Fact]
    public void There_is_exactly_one_shutdown_transition()
    {
        string code = Code(App);

        Assert.Equal(1, Regex.Count(code, @"_closing = true;"));
        Assert.Equal(1, Regex.Count(code, @"_coordinator\?\.BeginShutdown\(\)"));
        Assert.Equal(1, Regex.Count(code, @"_activationPipe\?\.BeginShutdown\(\)"));

        // Entered from a close that goes ahead, and from the failure path (#10); nowhere else, and once.
        string closing = Regex.Match(code, @"_window\.AppWindow\.Closing \+= [\s\S]*?\n        \};").Value;
        Assert.Contains("if (!e.Cancel)", closing, StringComparison.Ordinal);
        Assert.Contains("BeginShutdownOnce();", closing, StringComparison.Ordinal);
        Assert.Contains("BeginShutdownOnce();", Body(App, "ExitAfterFailure"), StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(code, @"BeginShutdownOnce\(\);"));

        string transition = Body(App, "BeginShutdownOnce");
        Assert.True(Index(transition, "if (_closing)") < Index(transition, "_closing = true;"), "A second entry must return before changing anything.");
    }

    [Fact]
    public void The_process_ends_itself_once_and_only_after_everything_is_released()
    {
        // TerminateProcess skips every finaliser and buffered write: one call, at the end of Closed, nothing before.
        string windows = string.Join('\n', Directory.EnumerateFiles(Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!, "*.cs").Select(f => Code(File.ReadAllText(f))));
        Assert.Equal(1, Regex.Count(windows, @"ProcessEnd\.Now\("));
        Assert.DoesNotMatch(@"TerminateProcess|GetCurrentProcess\(\)\.Kill", windows);

        string platform = string.Join('\n', Directory.EnumerateFiles(Path.GetDirectoryName(SourcePath("src", "Noto.Platform.Windows", "ProcessEnd.cs"))!, "*.cs").Select(f => Code(File.ReadAllText(f))));
        Assert.Equal(1, Regex.Count(platform, @"NativeMethods\.TerminateProcess\("));
        Assert.Contains("public static void Now(uint exitCode) => _ = NativeMethods.TerminateProcess(NativeMethods.GetCurrentProcess(), exitCode);", platform, StringComparison.Ordinal);
    }

    [Fact]
    public void Cleanup_runs_once_on_closed_icon_first()
    {
        // The window's Closed releases through the one method the failure paths use too (#10), then ends the process
        // itself: the framework's teardown after it can fault (R17), and nothing of Noto's is left for it to do.
        Assert.Matches(@"_window\.Closed \+= \(_, _\) =>\s*\{\s*ReleaseResources\(\);\s*ProcessEnd\.Now\(0\);\s*\};", Code(App));
        string closed = Body(App, "ReleaseResources");
        int tray = Index(closed, "_tray?.Dispose()");
        int hotkey = Index(closed, "_hotkey?.Dispose()");
        int database = Index(closed, "_database?.Release()");
        int pipe = Index(closed, "_activationPipe?.Dispose()");
        int ownership = Index(closed, "_ownership?.Dispose()");

        // The database file is closed before the mutex goes, and so before the process ends.
        Assert.True(tray < hotkey && hotkey < database && database < pipe && pipe < ownership, "Icon, hotkey, database, pipe, then the mutex.");
        Assert.Equal(1, Regex.Count(Code(App), @"_tray\?\.Dispose\(\)"));
        Assert.Matches(@"var database = new NotoDatabase\(paths\.DatabaseFile, log\);\s*_database = database;", Code(App));
    }

    [Fact]
    public void The_session_query_saves_synchronously_before_it_answers()
    {
        string ending = Code(Body(App, "OnSessionEnding"));

        Assert.True(Index(ending, "SaveBeforeHide()") < Index(ending, "e.Block("));
        Assert.DoesNotContain("TryEnqueue", ending, StringComparison.Ordinal);
        Assert.DoesNotContain("_closing", ending, StringComparison.Ordinal);
    }

    [Fact]
    public void The_session_end_saves_then_asks_the_one_close_path()
    {
        string ended = Code(Body(App, "OnSessionEnded"));

        Assert.True(Index(ended, "SaveBeforeHide()") < Index(ended, "WindowClose.Post(_windowHandle)"));
        Assert.DoesNotContain("TryEnqueue", ended, StringComparison.Ordinal);
        Assert.DoesNotContain("BeginShutdown", ended, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"_closing\s*=(?!=)", ended);
    }

    [Fact]
    public void Tray_input_is_ignored_once_closing()
    {
        Assert.Contains("if (_closing)", Body(App, "ActivateFromTray"), StringComparison.Ordinal);
        Assert.Contains("_closing", Body(App, "OnTrayMenuRequested"), StringComparison.Ordinal);
        Assert.Contains("if (_closing)", Body(App, "OnTrayCommand"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_icon_exists_only_for_the_owner_and_after_the_coordinator()
    {
        string launch = Body(App, "OnLaunched");
        int tray = Index(launch, "StartTray(preferences);");

        Assert.True(Index(launch, "ClaimDataRoot(") < tray, "A second launch never shows an icon.");
        Assert.True(Index(launch, "new WindowCoordinator(") < tray, "Every callback finds the coordinator wired.");
        Assert.True(tray < Index(launch, "_coordinator?.MarkReady()"), "Startup callbacks meet the startup rule.");
    }

    [Fact]
    public void The_notification_area_switch_only_adds_or_deletes_the_icon()
    {
        // TR1: the switch is applied at once by ApplyTrayIcon, from the setting's announcement, and it reaches the
        // icon through Show and Hide alone. Nothing of the lifetime (the hidden window, the session messages, the
        // ignored WM_CLOSE, Quit, the shutdown transition) is reachable from it.
        string code = Code(App);
        Assert.Matches(@"key == SettingKeys\.TrayIconEnabled\)\s*\{\s*ApplyTrayIcon\(preferences\);\s*\}", code);
        Assert.Equal(1, Regex.Count(code, @"ApplyTrayIcon\(preferences\);"));
        Assert.Equal(2, Regex.Count(code, @"\btray\.(Show|Hide)\("));
        Assert.Equal(0, Regex.Count(code, @"_tray\??\.(Show|Hide)\("));

        string apply = Code(Body(App, "ApplyTrayIcon"));
        Assert.Contains("tray.Show();", apply, StringComparison.Ordinal);
        Assert.Contains("tray.Hide();", apply, StringComparison.Ordinal);
        Assert.Contains("preferences.NotificationIcon", apply, StringComparison.Ordinal);

        foreach (string lifetime in new[] { "_closing", "Dispose", "Quit", "BeginShutdown", "WindowClose", "ProcessEnd", "SaveBeforeHide", "OnSession", "_coordinator", "_window", "_tray =", "TrayIcon.Create" })
        {
            Assert.DoesNotContain(lifetime, apply, StringComparison.Ordinal);
        }

        // In the platform: Show only adds, Hide only deletes, and nothing else in the file reads the switch except the
        // creation and the Explorer restart.
        string show = Code(Body(Tray, "Show"));
        string hide = Code(Body(Tray, "Hide"));
        Assert.Contains("Add();", show, StringComparison.Ordinal);
        Assert.DoesNotContain("Delete(", show, StringComparison.Ordinal);
        Assert.Contains("Delete();", hide, StringComparison.Ordinal);
        Assert.DoesNotContain("Add(", hide, StringComparison.Ordinal);

        foreach (string member in new[] { show, hide })
        {
            foreach (string lifetime in new[] { "Dispose", "DestroyWindow", "SetWindowSubclass", "RemoveWindowSubclass", "ShutdownBlock", "ReleaseBlock", "_blocking", "SessionEnd", "WM_" })
            {
                Assert.DoesNotContain(lifetime, member, StringComparison.Ordinal);
            }
        }

        Assert.Equal(6, Regex.Count(Code(Tray), @"\b_shown\b"));   // the field, IsShown, Create, Show, Hide, OnTaskbarCreated
        Assert.DoesNotContain("_shown", Code(Body(Tray, "Proc")), StringComparison.Ordinal);
        Assert.DoesNotContain("_shown", Code(Body(Tray, "OnQueryEndSession")), StringComparison.Ordinal);
        Assert.DoesNotContain("_shown", Code(Body(Tray, "OnEndSession")), StringComparison.Ordinal);
        Assert.DoesNotContain("_shown", Code(Body(Tray, "Dispose")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_icon_is_added_at_start_only_when_it_is_on_and_after_an_explorer_restart_only_while_on()
    {
        Assert.Contains("TrayIcon.Create(\"Noto\", preferences.NotificationIcon)", Body(App, "StartTray"), StringComparison.Ordinal);

        string create = Code(Body(Tray, "Create"));
        Assert.Matches(@"tray\._shown = shown;\s*if \(shown\)\s*\{\s*tray\.Add\(\);\s*\}", create);
        Assert.Equal(1, Regex.Count(create, @"\.Add\(\)"));

        string created = Code(Body(Tray, "OnTaskbarCreated"));
        Assert.Contains("if (_disposed || !_shown)", created, StringComparison.Ordinal);
        Assert.True(Index(created, "!_shown") < Index(created, "Delete();"), "A hidden icon returns before anything is deleted or added.");
        Assert.True(Index(created, "Delete();") < Index(created, "Add();"));
    }

    [Fact]
    public void The_lifetime_code_does_not_depend_on_the_icon()
    {
        // ADR-014: the hidden window is the session-ending save and the TaskbarCreated message, with the icon or not.
        string proc = Code(Body(Tray, "Proc"));

        Assert.Matches(@"case NativeMethods\.WM_QUERYENDSESSION:\s*return self\.OnQueryEndSession\(lParam\) \? 1 : 0;", proc);
        Assert.Matches(@"case NativeMethods\.WM_ENDSESSION:\s*self\.OnEndSession\(wParam != 0\);\s*return 0;", proc);
        Assert.Matches(@"case NativeMethods\.WM_CLOSE:\s*return 0;", proc);
        Assert.Contains("self.OnTaskbarCreated();", proc, StringComparison.Ordinal);
        Assert.DoesNotContain("IsAdded", Code(Body(Tray, "OnQueryEndSession")), StringComparison.Ordinal);
        Assert.DoesNotContain("IsAdded", Code(Body(Tray, "OnEndSession")), StringComparison.Ordinal);
        Assert.DoesNotContain("IsAdded", proc, StringComparison.Ordinal);

        // The menu rows are unchanged by the switch: TrayMenu.For takes the presence only.
        Assert.Matches(@"TrayMenuState state = TrayMenu\.For\(WindowActivation\.PresenceOf\(_windowHandle\)\);", Body(App, "OnTrayMenuRequested"));
    }

    [Fact]
    public void The_menu_is_show_clipboard_note_settings_and_quit_and_nothing_retired_is_handled()
    {
        // The owner's decision (2026-12-15): Hide, Keep Noto open and Start Noto with Windows left the menu. Hiding is
        // Escape, the shortcut and a click away; Keep Noto open is the header's pin (Ctrl+D); Start with Windows is Settings'.
        string menu = Body(App, "OnTrayMenuRequested");
        var offered = Regex.Matches(menu, @"new\(TrayCommand\.(\w+),").Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(["Show", "NoteFromClipboard", "Settings", "Quit"], offered);

        string handler = Body(App, "OnTrayCommand");

        foreach (string retired in new[] { "Hide", "KeepOpen", "StartWithWindows" })
        {
            Assert.DoesNotContain($"TrayCommand.{retired}", handler, StringComparison.Ordinal);
        }

        // The ids are the harness's and append-only: the retired members stay, marked as retired.

        Assert.Equal(3, Regex.Count(Tray, @"Retired \(2026-12-15"));
    }

    [Fact]
    public void The_menu_choice_is_returned_never_taken_from_a_command_message()
    {
        Assert.Contains("TPM_RETURNCMD", Body(Tray, "ShowMenu"), StringComparison.Ordinal);
        Assert.DoesNotContain("WM_COMMAND", Code(Tray), StringComparison.Ordinal);
    }

    [Fact]
    public void Landed_means_the_workspace_window_itself_is_in_front()
    {
        // The menu's hidden window takes the foreground; for a hidden Noto that
        // activation must not land (ADR-007 §4, ADR-014). The runtime test of
        // this observation depends on which window happens to be in front, so
        // the comparison itself is pinned here.
        string docked = File.ReadAllText(SourcePath("src", "Noto.Platform.Windows", "DockedWindow.cs"));

        Assert.Contains("self.OnActivateApp(wParam != 0, NativeMethods.GetForegroundWindow() == hwnd);", Code(docked), StringComparison.Ordinal);
    }

    [Fact]
    public void A_critical_session_end_is_never_refused()
    {
        Assert.Contains("ShouldBlock(args.Critical,", Body(Tray, "OnQueryEndSession"), StringComparison.Ordinal);
    }

    /// <summary>The source without line comments, so a comment cannot satisfy or fail a guard.</summary>
    private static string Code(string source) => Regex.Replace(source, @"//.*", string.Empty);

    /// <summary>A member's text, from its declaration to the next member at the same depth.</summary>
    private static string Body(string source, string member)
    {
        Match declaration = Regex.Match(source, $@"\n    (?:protected |private |public |internal )[^\n(]*\b{member}\(");
        Assert.True(declaration.Success, $"{member} was not found.");

        int start = declaration.Index;
        int end = source.IndexOf("\n    }\n", start, StringComparison.Ordinal);
        int expressionEnd = source.IndexOf(";\n\n", start, StringComparison.Ordinal);

        if (expressionEnd > start && (end < 0 || expressionEnd < end) && !source[start..expressionEnd].Contains('{', StringComparison.Ordinal))
        {
            return source[start..expressionEnd];
        }

        Assert.True(end > start, $"The end of {member} was not found.");
        return source[start..end];
    }

    private static int Index(string text, string value)
    {
        int index = text.IndexOf(value, StringComparison.Ordinal);
        Assert.True(index >= 0, $"'{value}' was not found.");
        return index;
    }

    /// <summary>Walks up to the repository root; a guard that silently skips is worse than none.</summary>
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
