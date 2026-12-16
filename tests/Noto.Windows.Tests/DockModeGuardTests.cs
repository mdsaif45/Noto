using System.Text.RegularExpressions;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Dock mode (#203, ADR-007 §4), held in the source: the strip is released on every normal way out of the process and
/// whenever the window is hidden, only the one platform class talks to the shell about it, and the Open Bar never
/// shows while Noto is. What the shell does with a real strip is not proved here: the desktop runs need a preflight.
/// </summary>
public sealed class DockModeGuardTests
{
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string App = Code(Path.Join(Windows, "App.xaml.cs"));
    private static readonly string Coordinator = Code(Path.Join(Windows, "WindowCoordinator.cs"));
    private static readonly string Platform = Path.GetDirectoryName(SourcePath("src", "Noto.Platform.Windows", "DockedWindow.cs"))!;

    // ---------------------------------------------------------------- every exit releases the strip

    [Fact]
    public void The_strip_is_released_before_the_instance_is_let_go_and_before_a_restart()
    {
        string release = Body(App, "ReleaseResources");
        int strip = release.IndexOf("_docked?.ReleaseReservation();", StringComparison.Ordinal);

        Assert.True(strip >= 0, "ReleaseResources must release the Dock strip.");
        Assert.True(strip < release.IndexOf("_database?.Release();", StringComparison.Ordinal));
        Assert.True(strip < release.IndexOf("_ownership?.Dispose();", StringComparison.Ordinal));
        Assert.True(strip < release.IndexOf("Relaunch.Start(", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_way_the_process_ends_goes_through_that_release()
    {
        // The window's Closed (Alt+F4, the taskbar, the tray's Quit, the session ending, a restart): release, then end.
        Assert.Matches(@"_window\.Closed \+= \(_, _\) =>\s*\{\s*ReleaseResources\(\);[\s\S]*?ProcessEnd\.Now\(0\);", App);

        // The failure paths: a startup that stops, and a failure at run time.
        Assert.Matches(@"ReleaseResources\(\);\s*Environment\.Exit\(StartupFailedExitCode\);", App);
        Assert.Matches(@"BeginShutdownOnce\(\);\s*ReleaseResources\(\);", Body(App, "ExitAfterFailure"));

        // Quit and the session's end both close the window, which is Closed above; neither ends the process itself.
        Assert.Contains("WindowClose.Request(_windowHandle);", Body(App, "Quit"), StringComparison.Ordinal);
        Assert.Contains("WindowClose.Post(_windowHandle);", Body(App, "OnSessionEnded"), StringComparison.Ordinal);
        Assert.DoesNotContain("ProcessEnd.Now", Body(App, "OnSessionEnded"), StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(App, @"ProcessEnd\.Now\("));

        // The strip is also released when the window is destroyed, whatever ended it.
        Assert.Contains("_reservation.Remove();", Body(Code(Path.Join(Platform, "DockedWindow.cs")), "OnDestroy"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_hide_gives_the_strip_back_where_the_window_is_hidden_and_nowhere_else_hides_it()
    {
        Assert.Matches(@"window\.AppWindow\.Hide\(\);\s*docked\.ReleaseReservation\(\);", Body(Coordinator, "HideWindow"));
        Assert.Equal(1, Regex.Count(Coordinator, @"AppWindow\.Hide\(\)"));
        Assert.Equal(2, Regex.Count(Coordinator, @"HideWindow\(\);\s*Hidden\?\.Invoke"));
    }

    [Fact]
    public void An_edge_change_gives_the_old_strip_back_and_a_shown_window_takes_the_new_one()
    {
        string platform = Code(Path.Join(Platform, "DockedWindow.cs"));

        Assert.Matches(@"_reservation\.Remove\(\);\s*Edge = edge;", Body(platform, "ChangeEdge"));
        Assert.Matches(@"docked\.ChangeEdge\(edge\);[\s\S]*?Redock\(\);", Body(Coordinator, "ChangeEdge"));
        Assert.Contains("? docked.ReserveOuterBounds(widthDip)", Body(Coordinator, "Redock"), StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- the rules of the mode

    [Fact]
    public void Dock_stops_a_loss_of_activation_hiding_the_window_and_only_that()
    {
        Assert.Contains("HideOnDeactivation: HideOnDeactivation && !_pinned && !_heldOpen && !_dockMode,", Coordinator, StringComparison.Ordinal);
    }

    [Fact]
    public void Turning_it_off_gives_the_strip_back_at_once_and_on_takes_it_at_once()
    {
        string body = Body(Coordinator, "SetDockMode");

        Assert.Matches(@"if \(!on\)\s*\{\s*docked\.ReleaseReservation\(\);\s*\}\s*bool shown = IsShown\(\);\s*if \(shown\)\s*\{\s*Redock\(\);", body);
    }

    [Fact]
    public void A_login_start_holds_nothing_until_it_is_shown()
    {
        // Dock is applied after the window exists, and a hidden window is never re-docked by it.
        Assert.Matches(@"if \(preferences\.Dock\)\s*\{\s*_coordinator\.SetDockMode\(true\);", App);
        Assert.Contains("private bool IsShown() => WindowActivation.PresenceOf(handle) is WorkspacePresence.Foreground or WorkspacePresence.Background;", Coordinator, StringComparison.Ordinal);
    }

    [Fact]
    public void Notifications_from_the_shell_are_posted_to_the_ui_thread_and_coalesced()
    {
        Assert.Contains("_docked.ReservationInvalidated += (_, _) => _coordinator?.OnReservationInvalidated();", App, StringComparison.Ordinal);

        string body = Body(Coordinator, "OnReservationInvalidated");

        Assert.Contains("_reservationRefreshQueued", body, StringComparison.Ordinal);
        Assert.Contains("window.DispatcherQueue.TryEnqueueGuarded(", body, StringComparison.Ordinal);

        // The window procedure answers the shell's callback, a display or DPI change and the end of a resize.
        string platform = Code(Path.Join(Platform, "DockedWindow.cs"));
        Assert.Contains("msg == AppBarReservation.CallbackMessage", platform, StringComparison.Ordinal);
        Assert.Matches(@"case NativeMethods\.WM_DISPLAYCHANGE:\s*case NativeMethods\.WM_DPICHANGED:\s*self\.OnReservationInvalidated\(\);", platform);
        Assert.Matches(@"ABN_FULLSCREENAPP\)\s*\{\s*Trace\.WriteLine\(", Body(platform, "OnAppBarNotification"));
    }

    // ---------------------------------------------------------------- the shell is talked to in one place

    [Fact]
    public void Only_the_reservation_class_calls_the_shell_about_the_strip()
    {
        var callers = Directory.EnumerateFiles(Platform, "*.cs")
            .Concat(Directory.EnumerateFiles(Windows, "*.cs"))
            .Where(f => File.ReadAllText(f).Contains("SHAppBarMessage(", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Order()
            .ToList();

        Assert.Equal(["AppBarReservation.cs", "NativeMethods.cs"], callers);
        Assert.Contains("hWnd = hwnd,", Code(Path.Join(Platform, "AppBarReservation.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Remove_is_idempotent_and_cannot_throw()
    {
        string reservation = Code(Path.Join(Platform, "AppBarReservation.cs"));
        string remove = Body(reservation, "Remove");

        Assert.Matches(@"if \(!_registered\)\s*\{\s*return;\s*\}\s*_registered = false;", remove);
        Assert.DoesNotContain("throw", remove, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- the Open Bar and Dock

    [Fact]
    public void The_open_bar_is_shown_only_while_noto_is_hidden_so_it_never_meets_the_strip()
    {
        Assert.Contains(
            "bool hidden = _settingsWindow is not { IsShown: true } && WindowActivation.PresenceOf(_windowHandle) is WorkspacePresence.Hidden or WorkspacePresence.Minimized;",
            Body(App, "ApplyOpenBar"),
            StringComparison.Ordinal);
        Assert.Contains("_coordinator.Hidden += (_, _) => ApplyOpenBar(preferences);", App, StringComparison.Ordinal);
        Assert.Contains("_coordinator.Shown += (_, _) => ApplyOpenBar(preferences);", App, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- the header toggle

    [Fact]
    public void The_dock_toggle_sits_after_the_pin_with_the_agreed_name_tooltip_and_help_text()
    {
        string xaml = File.ReadAllText(Path.Join(Windows, "MainWindow.xaml"));
        string toggle = Regex.Match(xaml, @"<ToggleButton\s[^>]*x:Name=""DockToggle""[^>]*>").Value;

        Assert.False(string.IsNullOrEmpty(toggle), "The dock toggle was not found.");
        Assert.True(xaml.IndexOf("x:Name=\"PinToggle\"", StringComparison.Ordinal) < xaml.IndexOf("x:Name=\"DockToggle\"", StringComparison.Ordinal));
        Assert.Contains("Style=\"{StaticResource HeaderToggleButtonStyle}\"", toggle, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.ToolTip=\"Dock Noto to the screen edge\"", toggle, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"Dock Noto to the screen edge\"", toggle, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.HelpText=\"Other windows resize to sit beside Noto instead of going under it.\"", toggle, StringComparison.Ordinal);

        // No chord is invented for it.
        Assert.DoesNotContain("AcceleratorKey", toggle, StringComparison.Ordinal);

        // The stored setting is what it shows: never declared checked, and Settings has no row for it.
        Assert.DoesNotContain("IsChecked", toggle, StringComparison.Ordinal);
        Assert.DoesNotContain("DockSetting", File.ReadAllText(Path.Join(Windows, "SettingsPage.xaml")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_dock_toggle_shows_and_writes_the_stored_setting_without_a_feedback_loop()
    {
        string main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
        string setDock = Body(main, "SetDock");

        // Only SetDock checks it from code, and it does so with the handler muted.
        Assert.Matches(@"_settingDock = true;\s*try\s*\{\s*DockToggle\.IsChecked = on;\s*\}\s*finally\s*\{\s*_settingDock = false;", setDock);
        Assert.Matches(@"if \(!_settingDock\)\s*\{\s*DockChanged\?\.Invoke\(this, DockToggle\.IsChecked == true\);", Body(main, "OnDockToggled"));
        Assert.DoesNotMatch(@"DockToggle\.IsChecked\s*=(?!=)", main.Replace(setDock, string.Empty, StringComparison.Ordinal));

        // Written through the typed preferences, shown at launch and on every change of the setting.
        Assert.Contains("preferences.SetDock(on)", App, StringComparison.Ordinal);
        Assert.Contains("main.SetDock(preferences.Dock);", App, StringComparison.Ordinal);
        Assert.Contains("_main?.SetDock(preferences.Dock);", Body(App, "OnSettingChanged"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_dock_glyph_is_dock_right_or_dock_left_by_the_edge()
    {
        // Segoe Fluent Icons DockRight U+E90D and DockLeft U+E90C, both also in Segoe MDL2 Assets.
        Assert.Contains("DockGlyph.Glyph = edge == DockEdge.Right ? \"\\uE90D\" : \"\\uE90C\";", Code(Path.Join(Windows, "MainWindow.xaml.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Switching_dock_draws_the_card_flush_or_floating_at_once_and_puts_the_resize_grip_on_it()
    {
        // D10: docked is flush (inset 0, square, bare), undocked floats. The stored setting reaches the card through
        // SetDock, which both the launch and the setting's change call, so the look switches without a restart.
        string main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
        string setDock = Body(main, "SetDock");
        Assert.Matches(@"_flush = on;\s*ApplyShape\(\);\s*DrawerShapeChanged\?\.Invoke\(this, EventArgs\.Empty\);", setDock);

        string app = Code(Path.Join(Windows, "App.xaml.cs"));
        Assert.Matches(@"_coordinator\.SetDockMode\(preferences\.Dock\);\s*_main\?\.SetDock\(preferences\.Dock\);", app);
        Assert.Contains("main.SetDock(preferences.Dock);", app, StringComparison.Ordinal);

        // The resize grip is on the card: moved in by the card's inset, which is nothing when docked, so the placement
        // runs again when the shape changes.
        Assert.Contains("window.DrawerShapeChanged += (_, _) => Place();", app, StringComparison.Ordinal);
        Assert.Contains("int inset = (int)Math.Round(window.DrawerInset * scale);", app, StringComparison.Ordinal);
        Assert.Contains("internal double DrawerInset => _shaped?.Inset ?? 0;", main, StringComparison.Ordinal);
    }

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"(private|internal|public)( static)? [\w?<>,\s]+ {method}\(");
        Assert.True(declaration.Success, $"Not found: {method}");
        int open = source.IndexOf('{', declaration.Index);
        int depth = 0;

        for (int i = open; i < source.Length; i++)
        {
            depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;

            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"Unbalanced body for {method}");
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
