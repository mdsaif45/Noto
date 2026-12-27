using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// How the application wires the drawer (#16 slice 6), checked in its source.
/// </summary>
/// <remarks>
/// Like <see cref="SingleInstanceWiringGuardTests"/>: this project must not
/// reference <c>Noto.Windows</c>, so the wiring is read rather than loaded.
/// These pin the rules a lucky timing would let a runtime run miss: the window
/// never hides itself, every dismissal goes to the one coordinator, a
/// deactivation comes from <c>WM_ACTIVATEAPP</c> and is decided after the fact
/// only while its generation holds, topmost does not depend on docking, and
/// pin is never stored.
/// </remarks>
public sealed partial class WorkspaceDrawerGuardTests
{
    private static readonly string App = File.ReadAllText(SourcePath("App.xaml.cs"));
    private static readonly string Main = File.ReadAllText(SourcePath("MainWindow.xaml.cs")) + '\n' + File.ReadAllText(SourcePath("MainWindow.Header.cs"));
    private static readonly string Coordinator = File.ReadAllText(SourcePath("WindowCoordinator.cs"));
    private static readonly string MainXaml = File.ReadAllText(SourcePath("MainWindow.xaml"));

    [Fact]
    public void The_window_never_hides_itself()
    {
        // A flyout dismissing itself (the folder-delete confirmation, Move to › New folder…) is not the window hiding.
        Assert.DoesNotMatch(@"(?<!flyout)\.Hide\(\)", Code(Main));
        Assert.Equal(4, Regex.Count(Code(Main), @"flyout\.Hide\(\)"));
        Assert.DoesNotContain("ShowWindow", Code(Main), StringComparison.Ordinal);
    }

    [Fact]
    public void Ctrl_W_and_a_hiding_Escape_ask_to_be_dismissed()
    {
        Assert.Contains("DismissRequested?.Invoke(", Body(Main, "OnDismissAccelerator"), StringComparison.Ordinal);
        Assert.Contains("DismissRequested?.Invoke(", Body(Main, "OnEscape"), StringComparison.Ordinal);
    }

    [Fact]
    public void Entering_a_folder_moves_keyboard_focus_onto_the_note_surface_where_Escape_is_heard()
    {
        // Collapsing the folder list takes keyboard focus with it, and the framework hands it to a header button,
        // where Escape does nothing (measured, by Ctrl+Down and on every build before this). Entering moves focus onto
        // the note surface after the read, as leaving moves it back.
        string enter = Code(Body(Main, "void EnterFolder"));
        Assert.True(
            Index(enter, "DispatcherQueue.TryEnqueueGuarded(RefreshNotes);")
                < enter.LastIndexOf("DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, MoveFocusToNotes);", StringComparison.Ordinal));
        Assert.Matches(
            @"Button header = IsSideBySide \? NotesMoreButton : BackButton;\s*Control destination = _noteState != NoteState\.Loaded \? header : Notes\.Count > 0 \? NoteList : EmptyNewNoteButton;[\s\S]*?if \(destination == EmptyNewNoteButton\)\s*\{\s*EmptyNotes\.UpdateLayout\(\);\s*\}\s*if \(!destination\.Focus\(FocusState\.Programmatic\)\)\s*\{\s*_ = header\.Focus\(FocusState\.Programmatic\);",
            Code(Body(Main, "MoveFocusToNotes")));

        // Every destination is inside the note surface, and that surface hears Escape.
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement noteRoot = XDocument.Parse(MainXaml).Descendants().Single(e => (string?)e.Attribute(x + "Name") == "NoteRoot");
        Assert.Equal("OnNoteRootKeyDown", (string?)noteRoot.Attribute("KeyDown"));
        Assert.Contains(noteRoot.Descendants(), e => (string?)e.Attribute(x + "Name") == "BackButton");
        Assert.Contains(noteRoot.Descendants(), e => (string?)e.Attribute(x + "Name") == "NoteList");
        Assert.Contains(noteRoot.Descendants(), e => (string?)e.Attribute(x + "Name") == "EmptyNewNoteButton");
        Assert.Matches(@"e\.Key == VirtualKey\.Escape\)\s*\{\s*e\.Handled = OnEscape\(SearchSurface is null \? WorkspaceSurface\.NoteList : WorkspaceSurface\.Search\);", Code(Body(Main, "OnNoteRootKeyDown")));
    }

    [Fact]
    public void A_dismissal_goes_to_the_one_coordinator_as_a_dismissal()
    {
        Assert.Contains("_coordinator?.OnActivationRequested(WorkspaceRequest.Dismiss,", Body(App, "OnDismissRequested"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_deactivation_comes_from_WM_ACTIVATEAPP_not_from_reading_the_foreground()
    {
        Assert.Contains("_docked.AppActivationChanged += (_, e) => OnAppActivationChanged(e);", App, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\.Activated \+=", Code(App));
        Assert.DoesNotContain("ForegroundIsThisProcess", Code(App), StringComparison.Ordinal);
        Assert.DoesNotContain("GetForegroundWindow", Code(App), StringComparison.Ordinal);
    }

    [Fact]
    public void A_deactivation_is_recorded_now_and_decided_after_the_fact_with_its_generation()
    {
        string handler = Body(App, "OnAppActivationChanged");

        Assert.True(Index(handler, "_coordinator.OnAppActivated()") < Index(handler, "_coordinator.OnAppDeactivated()"),
            "A return of activation is handled on its own path, before any deactivation.");
        int left = Index(handler, "_coordinator.OnAppDeactivated()");
        int posted = handler.IndexOf("TryEnqueueGuarded(", left, StringComparison.Ordinal);

        Assert.True(posted > left, "The generation is taken inside the activation change, before anything is posted.");
        Assert.True(posted < Index(handler, "_coordinator.OnDeactivationRequested(generation,"),
            "The deactivation is decided on the dispatcher, carrying its generation.");
    }

    [Fact]
    public void A_deactivation_hides_only_while_its_generation_is_current()
    {
        Assert.Contains("Handle(WorkspaceRequest.Deactivated, requestTime, _activation.IsCurrent(generation),", Body(Coordinator, "OnDeactivationRequested"), StringComparison.Ordinal);
        Assert.Contains("Handle(request, requestTime, generationCurrent: false,", Body(Coordinator, "OnActivationRequested"), StringComparison.Ordinal);
        Assert.Contains("GenerationCurrent: generationCurrent", Body(Coordinator, "Handle"), StringComparison.Ordinal);
        Assert.Contains("_activation.Deactivated()", Body(Coordinator, "OnAppDeactivated"), StringComparison.Ordinal);
        Assert.Contains("_activation.Activated()", Body(Coordinator, "OnAppActivated"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_activation_is_recorded_now_and_reconciled_after_the_fact_with_its_generation()
    {
        string handler = Body(App, "OnAppActivationChanged");
        Assert.Matches(@"if \(change\.Active\)\s*\{\s*int returned = _coordinator\.OnAppActivated\(\);", handler);
        int returned = Index(handler, "_coordinator.OnAppActivated()");
        int posted = handler.IndexOf("TryEnqueueGuarded(", returned, StringComparison.Ordinal);

        Assert.True(posted > returned, "The generation is taken inside the activation change, before anything is posted.");
        Assert.True(posted < Index(handler, "_coordinator.OnActivationReturned(returned, landed,"),
            "The reconciliation is decided on the dispatcher, carrying its generation and what the message observed.");
        Assert.True(Index(handler, "bool landed = change.Landed;") < posted,
            "Whether the activation landed is taken from the message, before anything is posted.");
        Assert.Contains("Handle(WorkspaceRequest.Activated, requestTime, _activation.IsCurrent(generation),", Body(Coordinator, "OnActivationReturned"), StringComparison.Ordinal);
        Assert.Contains("landed={landed}\", landed);", Body(Coordinator, "OnActivationReturned"), StringComparison.Ordinal);
        Assert.Contains("ActivationLanded: activationLanded", Body(Coordinator, "Handle"), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_request_is_judged_with_the_resize_state_unconditionally()
    {
        // The resize drop is Decide's (unit-tested); this pins that the
        // coordinator hands it the real state for every request kind,
        // deactivations included. Mutant R17 made it conditional and no runtime
        // route could time a foreign activation inside a drag to catch it.
        Assert.Matches(@"\n\s+docked\.IsResizing,\r?\n", Body(Coordinator, "Handle"));
    }

    [Fact]
    public void Bringing_the_window_forward_makes_every_pending_deactivation_stale()
    {
        string handle = Body(Coordinator, "Handle");
        int forward = Index(handle, "if (WorkspaceToggle.BringsForward(action))");

        Assert.True(forward < Index(handle, "_activation.BroughtForward()"));
        Assert.True(Index(handle, "_activation.BroughtForward()") < Index(handle, "switch (action)"),
            "Recorded before the window is touched, so a refused foreground cannot skip it.");
    }

    [Fact]
    public void Topmost_is_set_at_launch_whether_or_not_docking_succeeded()
    {
        string launch = Body(App, "OnLaunched");
        int topmost = Index(launch, "WindowCoordinator.EnsureTopmost(_window)");

        Assert.True(Index(launch, "DockAtLaunch(") < topmost, "Topmost is set after docking is attempted.");
        Assert.True(topmost < Index(launch, "if (_docked is not null)"), "Topmost does not depend on docking having succeeded.");
    }

    [Fact]
    public void Every_path_that_shows_asserts_topmost()
    {
        string forward = Body(Coordinator, "BringForward");

        Assert.True(Index(forward, "EnsureTopmost(window)") < Index(forward, "BringToForeground("));
    }

    [Fact]
    public void Every_hide_saves_first()
    {
        // Slice 1.3: the save is HideTransition's gate (Begin, and Complete for text typed while the content left;
        // both tested in HideTransitionTests). Every hide is in a HideNow branch, which only a save reaches.
        string hide = Body(Coordinator, "Hide");

        Assert.True(Index(hide, "_hide.Begin(saveBeforeHide, motion.Enabled)") < Index(hide, "HideWindow()"));
        Assert.Contains("_hide.Complete(generation, saveBeforeHide)", Body(Coordinator, "OnExitCompleted"), StringComparison.Ordinal);
        // The one AppWindow.Hide() is in HideWindow(), which every HideNow branch calls (and gives the Dock strip back, #203).
        Assert.Equal(1, Regex.Count(Coordinator, @"AppWindow\.Hide\(\)"));
        Assert.Equal(Regex.Count(Coordinator, @"HideWindow\(\);"), Regex.Count(Coordinator, @"case HideStep\.HideNow:\s*HideWindow\(\);"));
    }

    [Fact]
    public void Deactivation_may_hide_only_with_the_setting_on_and_not_pinned()
    {
        // Read at each deactivation from the stored setting, kept current by the composition root (Slice 1).
        Assert.Contains("HideOnDeactivation: HideOnDeactivation && !_pinned", Coordinator, StringComparison.Ordinal);
    }

    [Fact]
    public void Pin_is_never_stored()
    {
        Assert.DoesNotContain(".Write(", Body(Main, "SetPinned"), StringComparison.Ordinal);
        Assert.DoesNotMatch(@"Write\(|Settings", Regex.Match(App, @"main\.PinChanged \+=[\s\S]*?\};").Value);
    }

    [Fact]
    public void Every_launch_starts_unpinned()
    {
        // ADR-007 §4, A9: Keep Noto open is session-only. Nothing restores it: the field starts off, only SetPinned changes it,
        // and the launch never calls that. The eye that shows it is there only while it is on.
        Assert.Contains("private bool _pinned;", Main, StringComparison.Ordinal);
        string setPinned = Body(Main, "SetPinned");
        Assert.Contains("_pinned = pinned;", setPinned, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\b_pinned\s*=(?!=)", Code(Main.Replace(setPinned, string.Empty, StringComparison.Ordinal)));
        Assert.DoesNotContain("SetPinned(", Body(App, "OnLaunched"), StringComparison.Ordinal);

        foreach (string name in new[] { "FoldersKeepOpenToggle", "KeepOpenToggle" })
        {
            string toggle = Regex.Match(MainXaml, $@"<ToggleButton\s[^>]*x:Name=""{name}""[^>]*>").Value;
            Assert.Contains("Visibility=\"Collapsed\"", toggle, StringComparison.Ordinal);
            Assert.Contains("AutomationProperties.Name=\"Keep Noto open\"", toggle, StringComparison.Ordinal);
            Assert.DoesNotContain("IsChecked", toggle, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Ctrl_D_toggles_keep_noto_open_from_the_window_root_through_the_one_pin_path()
    {
        // #146: inside Noto only. One accelerator, on the window's root so every surface reaches it, and it goes through
        // SetPinned, as More and the eye do, so the header shows the state and PinChanged stays the one path. Announced.
        Assert.Equal(1, Regex.Count(MainXaml, @"<KeyboardAccelerator Key=""D"" Modifiers=""Control"" Invoked=""OnKeepOpenAccelerator"" />"));
        string handler = Body(Main, "OnKeepOpenAccelerator");
        Assert.Contains("args.Handled = true;", handler, StringComparison.Ordinal);
        Assert.Contains("SetPinned(!_pinned);", handler, StringComparison.Ordinal);
        Assert.Contains("Toggle(\"Keep Noto open\", \"Ctrl+D\", Icons.KeepOpen, _pinned, () => SetPinned(!_pinned),", Body(Main, "OnMoreClick"), StringComparison.Ordinal);
        Assert.Contains("SetPinned(false);", Body(Main, "OnKeepOpenToggleClick"), StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(Main, @"PinChanged\?\.Invoke\("));
        Assert.Contains("Announce(", handler, StringComparison.Ordinal);
        Assert.DoesNotContain("OnKeepOpenAccelerator", App, StringComparison.Ordinal);
    }

    [Fact]
    public void The_header_has_a_search_button_and_the_name_box_is_hidden_until_new_asks_for_it()
    {
        // F5 (#148): a search button beside More, opening Search through the one path Ctrl+F uses; in More where there is no room.
        Assert.True(Index(MainXaml, "x:Name=\"SearchButton\"") < Index(MainXaml, "x:Name=\"NotesMoreButton\""));
        Assert.Matches(@"if \(inFolder && IsNarrow && Notes\.Count > 0\)\s*\{\s*menu\.Items\.Add\(WithIcon\(SearchSurface is null \? MenuItem\(""Search"", ""Ctrl\+F"", ToggleSearch\) : MenuItem\(""Close search"", string\.Empty, ToggleSearch\), Icons\.Search\)\);", Body(Main, "OnMoreClick"));
        Assert.Contains("Click=\"OnSearchClick\"", Regex.Match(MainXaml, @"<ToggleButton\s[^>]*x:Name=""SearchButton""[^>]*>").Value, StringComparison.Ordinal);
        string search = File.ReadAllText(SourcePath("MainWindow.Search.cs"));
        Assert.Contains("private void OnSearchClick(object sender, RoutedEventArgs e) => ToggleSearch();", search, StringComparison.Ordinal);
        Assert.Matches(@"if \(SearchSurface is null\)\s*\{\s*OpenSearch\(\);\s*\}\s*else\s*\{\s*CloseSearch\(\);\s*\}", search);
        Assert.Contains("SearchButton.IsChecked = SearchSurface is not null;", Main, StringComparison.Ordinal);

        // The name box is not on the landing until it is asked for (D10): collapsed unless it was asked for (+ in the
        // header, Ctrl+N, the menu's New folder and the empty state's New folder all go through FocusInput) or it holds a
        // name. No folders no longer opens it: the empty state does.
        Assert.Matches(@"<Grid\s+x:Name=""CreateRow""[^>]*Visibility=""Collapsed""", MainXaml);
        string update = Body(Main, "UpdateCreateRow");
        Assert.Contains("bool open = _creating || FolderNameInput.Text.Length > 0;", update, StringComparison.Ordinal);
        Assert.Contains("CreateRow.Visibility = open ? Visibility.Visible : Visibility.Collapsed;", update, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateRow.Visibility = _creating || IsEmpty", Main, StringComparison.Ordinal);
        Assert.Matches(@"private void FocusInput\(\)\s*\{\s*CloseSearch\(restoreFocus: false\);\s*_creating = true;\s*UpdateCreateRow\(\);", Code(Main));
        Assert.Contains("FocusInput();", Body(Main, "OnNewFolderClick"), StringComparison.Ordinal);
        Assert.Contains("FocusInput();", Body(Main, "OnCreateAccelerator"), StringComparison.Ordinal);
        Assert.Contains("MenuItem(\"New folder\", \"Ctrl+N\", FocusInput)", Main, StringComparison.Ordinal);

        // Closed again once the folder is made, and on Escape.
        Assert.Matches(@"FolderNameInput\.Text = string\.Empty;\s*_creating = false;\s*_selectedId = created;", Main);
        Assert.Matches(@"case VirtualKey\.Escape:[\s\S]*?_creating = false;\s*UpdateCreateRow\(\);", Body(Main, "OnCreateInputKeyDown"));
    }

    /// <summary>The source without line comments, so a comment cannot satisfy or fail a guard.</summary>
    private static string Code(string source) => Regex.Replace(source, @"//.*", string.Empty);

    /// <summary>A member's text, from its declaration to the next member at the same depth.</summary>
    private static string Body(string source, string member)
    {
        Match declaration = Regex.Match(source, $@"\n    (?:protected |private |public |internal )[^\n]*\b{member}\(");
        Assert.True(declaration.Success, $"{member} was not found.");

        int start = declaration.Index;
        int end = source.IndexOf("\n    }\n", start, StringComparison.Ordinal);
        int expressionEnd = source.IndexOf(";\n\n", start, StringComparison.Ordinal);

        // An expression-bodied member ends at its semicolon.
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
    private static string SourcePath(string file)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Join(directory.FullName, "src", "Noto.Windows", file);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate src/Noto.Windows/{file} by walking up from {AppContext.BaseDirectory}");
    }
}
