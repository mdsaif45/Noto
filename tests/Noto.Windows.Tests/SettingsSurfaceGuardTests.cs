using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Slice 1's settings surface, held in the source: each preference has one write path and one owner that applies it at
/// once; Start with Windows has one source of truth, Windows'; Settings is a fourth surface that is left back to where
/// it was opened, with focus restored; it is reached by Ctrl+, from every surface, the header and the tray; and it is
/// built only while open. What the running application does with all of this is the settings harness's to prove
/// (tools/validation/Invoke-Settings.ps1), on a frozen Release build.
/// </summary>
public sealed class SettingsSurfaceGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string App = Code(Path.Join(Windows, "App.xaml.cs"));
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs")) + '\n' + Code(Path.Join(Windows, "MainWindow.Header.cs"));
    private static readonly string Page = Code(Path.Join(Windows, "SettingsPage.xaml.cs"));
    private static readonly string Coordinator = Code(Path.Join(Windows, "WindowCoordinator.cs"));
    private static readonly string Preferences = Code(SourcePath("src", "Noto.UseCases", "Workspace", "WorkspacePreferences.cs"));
    private static readonly XDocument PageXaml = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));
    private static readonly XDocument MainXaml = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));
    private static readonly string SettingsWindowCode = Code(Path.Join(Windows, "SettingsWindow.xaml.cs"));
    private static readonly XDocument SettingsWindowXaml = XDocument.Load(Path.Join(Windows, "SettingsWindow.xaml"));

    // ---------------------------------------------------------------- one write path, one owner each

    [Fact]
    public void Every_preference_settings_can_write_has_exactly_one_owner_that_applies_it_at_once()
    {
        // The setting, and the one place its runtime effect is applied. A setter with no owner here would store a
        // choice that does nothing until a restart; one with two would apply it twice.
        (string Key, string Owner)[] owners =
        [
            ("AppearanceTheme", @"ApplyTheme\(_main, preferences\.Theme\)"),
            ("AppearanceThemeFile", @"_themes\.Apply\(preferences\.ThemeFile, _main\.Drawer\)"),
            ("AppearanceNoteFont", @"_main\.ApplyNoteText\(preferences\.NoteFont, preferences\.NoteSize\)"),
            ("AppearanceNoteSize", @"_main\.ApplyNoteText\(preferences\.NoteFont, preferences\.NoteSize\)"),
            ("AppearanceLineHeight", @"NoteSpacing\.Apply\(preferences\.LineHeight, preferences\.ParagraphSpacing\)"),
            ("AppearanceParagraphSpacing", @"NoteSpacing\.Apply\(preferences\.LineHeight, preferences\.ParagraphSpacing\)"),
            ("AppearanceNoteColorStyle", @"_main\.ApplyNoteColorStyle\(preferences\.NoteColorStyle\)"),
            ("AppearanceNewNoteColor", @"_main\.NewNoteColor = preferences\.NewNoteColor"),
            ("AppearanceColorChips", @"MarkdownReadView\.ShowsColorChips = preferences\.ColorChips"),
            ("BackupAutomatic", @"_ = CheckAutomaticBackup\(\)"),
            ("BackupFrequency", @"_ = CheckAutomaticBackup\(\)"),
            ("BackupFolder", @"_ = CheckAutomaticBackup\(\)"),
            ("EditorFormatToolbarPlacement", @"NoteEditorHost\.FormatToolbarPlacement = preferences\.FormatToolbar"),
            ("EditorPasteCodeBlock", @"NoteEditorHost\.PastesCodeBlock = preferences\.PasteCodeBlock"),
            ("EditorCheckedTasksToBottom", @"NoteEditorHost\.MovesCheckedTasks = preferences\.CheckedTasksToBottom"),
            ("EditorFileLinks", @"_main\.ApplyFileLinks\(preferences\.FileLinks\)"),
            ("EditorColorCopyFormat", @"MarkdownReadView\.ColorCopyFormat = preferences\.ColorCopyFormat"),
            ("ImportingPicture", @"NoteEditorHost\.PictureDrops = preferences\.PictureDrop"),
            ("ImportingTextFile", @"NoteEditorHost\.TextFileDrops = preferences\.TextFileDrop"),
            ("ImportingRecycleFiles", @"_main\.RecyclesImportedFiles = preferences\.RecycleImportedFiles"),
            ("ExportingPictureBackground", @"_main\.PictureExport = preferences\.PictureExport"),
            ("ExportingPictureMargins", @"_main\.PictureExport = preferences\.PictureExport"),
            ("ExportingPictureShape", @"_main\.PictureExport = preferences\.PictureExport"),
            ("ExportingPictureFooter", @"_main\.PictureExport = preferences\.PictureExport"),
            ("WorkspaceEdge", @"_coordinator\?\.ChangeEdge\(DockEdges\.From\(preferences\.Edge\)\)"),
            ("WorkspaceEscape", @"_main\.Escape = preferences\.Escape"),
            ("WorkspaceHideOnDeactivation", @"_coordinator\.HideOnDeactivation = preferences\.HideOnDeactivation"),
            ("WorkspaceDock", @"_coordinator\.SetDockMode\(preferences\.Dock\)"),
            ("WorkspaceSingleClickOpen", @"_main\.SingleClickOpen = preferences\.SingleClickOpen"),
            ("WorkspaceCtrlEnterHides", @"_main\.CtrlEnterHides = preferences\.CtrlEnterHides"),
            ("HotSideEnabled", @"ApplyEdgeReveal\(preferences\)"),
            ("DragRevealEnabled", @"ApplyEdgeReveal\(preferences\)"),
            ("OpenBarMode", @"ApplyOpenBar\(preferences\)"),
            ("OpenBarDrop", @"ApplyOpenBar\(preferences\)"),
            ("TrayIconEnabled", @"ApplyTrayIcon\(preferences\)"),
            ("NotesNewPlacement", @"_main\.NewNotePlacement = preferences\.NewNotePlacement"),
            ("NotesNewMode", @"_main\.NewNoteMode = preferences\.NewNoteMode"),
            ("NotesAskFolder", @"_main\.AskFolder = preferences\.AskFolder"),
            ("HotkeyEnabled", @"ApplyHotkeyEnabled\(settings, GlobalAction\.ShowHide, preferences\.HotkeyEnabled\)"),
            ("NewNoteHotkeyEnabled", @"ApplyHotkeyEnabled\(settings, GlobalAction\.NewNote, preferences\.NewNoteHotkeyEnabled\)"),
            ("ClipboardNoteHotkeyEnabled", @"ApplyHotkeyEnabled\(settings, GlobalAction\.NoteFromClipboard, preferences\.ClipboardNoteHotkeyEnabled\)"),
            ("SearchHotkeyEnabled", @"ApplyHotkeyEnabled\(settings, GlobalAction\.Search, preferences\.SearchHotkeyEnabled\)"),
            ("ChangeSideHotkeyEnabled", @"ApplyHotkeyEnabled\(settings, GlobalAction\.ChangeSide, preferences\.ChangeSideHotkeyEnabled\)"),
            ("KeepOpenHotkeyEnabled", @"ApplyHotkeyEnabled\(settings, GlobalAction\.KeepOpen, preferences\.KeepOpenHotkeyEnabled\)"),
        ];

        var written = Regex.Matches(Preferences, @"public bool Set\w+\([^)]*\) => TryWrite\(SettingKeys\.(\w+),").Select(m => m.Groups[1].Value).ToHashSet();
        string apply = Body(App, "OnSettingChanged");

        // The bindings are the exception, by design (Slice 1.2b): each is registered BEFORE it is written, by the rebind,
        // so the store's announcement must not apply it a second time. Opening the last folder at start (#193) is the
        // other: it is read once, at start, and has nothing to apply while Noto runs.
        Assert.Equal(owners.Select(o => o.Key).Append("HotkeyBinding").Append("NewNoteHotkeyBinding").Append("ClipboardNoteHotkeyBinding").Append("SearchHotkeyBinding").Append("ChangeSideHotkeyBinding").Append("KeepOpenHotkeyBinding").Append("WorkspaceOpenLastFolder").ToHashSet(), written);
        Assert.DoesNotContain("SettingKeys.WorkspaceOpenLastFolder", apply, StringComparison.Ordinal);
        Assert.Contains("OpenLastFolderOnStart = preferences.OpenLastFolder,", App, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKeys.HotkeyBinding", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKeys.NewNoteHotkeyBinding", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKeys.ClipboardNoteHotkeyBinding", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKeys.SearchHotkeyBinding", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKeys.ChangeSideHotkeyBinding", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKeys.KeepOpenHotkeyBinding", apply, StringComparison.Ordinal);

        foreach (var (key, owner) in owners)
        {
            Assert.Equal(1, Regex.Count(apply, $@"key == SettingKeys\.{key}\b"));
            Assert.Matches($@"key == SettingKeys\.{key}\b[^{{]*\{{\s*{owner};", apply);
        }

        // Subscribed once, after every owner exists. (The log's own level subscription, #7, comes earlier by design: the
        // log must follow its level from before the window exists.)
        const string subscription = "settings.SettingChanged += (_, e) => OnSettingChanged(e.Key, settings, preferences);";
        Assert.Equal(1, Regex.Count(App, Regex.Escape(subscription)));
        Assert.True(App.IndexOf(subscription, StringComparison.Ordinal) > App.IndexOf("_coordinator = new WindowCoordinator(", StringComparison.Ordinal));
    }

    [Fact]
    public void A_change_from_another_thread_is_applied_on_the_ui_thread()
    {
        string apply = Body(App, "OnSettingChanged");

        Assert.Matches(@"if \(!_window\.DispatcherQueue\.HasThreadAccess\)\s*\{\s*_ = _window\.DispatcherQueue\.TryEnqueueGuarded\(\(\) => OnSettingChanged\(key, settings, preferences\)\);\s*return;", apply);
    }

    [Fact]
    public void The_settings_surface_writes_only_through_the_typed_preferences_and_never_a_second_store()
    {
        // No direct database, registry or setting-key access: the store has one writer per preference, and Start with
        // Windows is Windows' own registration, set through the same path the tray uses.
        string[] forbidden = ["ISettingsStore", "SqliteSettingsStore", "SettingKeys", "Registry", "LoginRegistration", "Process.Start", ".Write("];

        var used = forbidden.Where(f => Page.Contains(f, StringComparison.Ordinal)).ToList();
        Assert.True(used.Count == 0, "Settings page bypasses the typed preferences: " + string.Join(", ", used));
        Assert.Equal(44, Regex.Count(Page, @"Write\(p => [^;]*p\.Set\w+\("));
        Assert.Contains("_context.SetLogin(requested)", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void Start_with_windows_has_one_source_of_truth_shared_by_the_tray_and_settings()
    {
        // One registration object, created once; the tray flips it and Settings sets it, both judged on what Windows has.
        Assert.Equal(1, Regex.Count(App, @"_login = Environment\.ProcessPath is string executable \? LoginRegistration\.ForCurrentUser\(executable\) : null;"));
        Assert.Contains("_login?.State()", App, StringComparison.Ordinal);
        Assert.Matches(@"LoginStartupState before = _login\.State\(\);[\s\S]*\(LoginStartupState\.Off, true\) => _login\.Enable\(\),\s*\(LoginStartupState\.On, false\) => _login\.Disable\(\),\s*_ => before,", Body(App, "SetLoginStartup"));
        Assert.DoesNotContain("SettingKeys", Body(App, "SetLoginStartup"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_theme_is_set_on_the_drawer_before_the_first_frame_and_system_follows_windows()
    {
        string theme = Body(App, "ApplyTheme");

        // On the drawer, not the window's content, which is pinned Dark under a see-through window (F2). The Settings
        // window (#386) gets the same theme on its own solid root, when it is applied and when the window is made.
        Assert.Contains("FrameworkElement drawer = window.Drawer;", theme, StringComparison.Ordinal);
        Assert.Contains("_settingsWindow?.ApplyTheme(element);", theme, StringComparison.Ordinal);
        Assert.Contains("SettingsContent.RequestedTheme = theme;", SettingsWindowCode, StringComparison.Ordinal);
        // The caption is DWM's and follows Windows' app mode, not the page: it is told the page's theme and surface colour when the
        // theme is applied, when the page loads or changes theme, and when the kept window is shown again.
        string caption = Body(SettingsWindowCode, "SyncCaption");
        Assert.Contains("WindowChrome.Apply(Handle, SettingsContent.ActualTheme == ElementTheme.Dark, highContrast, surface);", caption, StringComparison.Ordinal);
        Assert.Contains("SettingsContent.ActualThemeChanged += (_, _) => SyncCaption();", SettingsWindowCode, StringComparison.Ordinal);
        Assert.Contains("SettingsContent.Loaded += (_, _) => SyncCaption();", SettingsWindowCode, StringComparison.Ordinal);
        Assert.Contains("SyncCaption();\n        _ = WindowActivation.BringToForeground(Handle);", SettingsWindowCode.Replace("\r\n", "\n"), StringComparison.Ordinal);
        string opening = Body(App, "OpenSettingsWindow");
        Assert.True(Index(opening, "window.ApplyTheme(ThemeFor(_preferences.Theme));") < Index(opening, "window.Activate();"));
        Assert.Contains("internal FrameworkElement Drawer => WorkspaceContent;", Main, StringComparison.Ordinal);
        Assert.True(App.IndexOf("ApplyTheme(main, preferences.Theme);", StringComparison.Ordinal) < App.IndexOf("_window.Activate();", StringComparison.Ordinal));

        // "System" is the Windows app mode, read when applied, never inherited from the pinned root; and followed live.
        Assert.Matches(@"WorkspaceTheme\.Light => ElementTheme\.Light,\s*WorkspaceTheme\.Dark => ElementTheme\.Dark,\s*_ => SystemIsDark\(\) \? ElementTheme\.Dark : ElementTheme\.Light,", Body(App, "ThemeFor"));
        Assert.DoesNotContain("ElementTheme.Default", App, StringComparison.Ordinal);
        Assert.Contains("SystemColors.ColorValuesChanged += (_, _) => _ = main.DispatcherQueue.TryEnqueueGuarded(() => ApplyTheme(main, preferences.Theme));", App, StringComparison.Ordinal);

        // A dialog themes from the window's content, so it is given the drawer's theme.
        Assert.Contains("RequestedTheme = over.ActualTheme,", Code(Path.Join(Windows, "NotoDialog.cs")), StringComparison.Ordinal);
        Assert.Matches(@"NotoDialog\.Ask\(\s*Drawer,", Code(Path.Join(Windows, "MainWindow.Links.cs")));

        // And the Settings window's own dialogs are given the theme of the page that opens them.
        Assert.Equal(2, Directory.EnumerateFiles(Windows, "SettingsPage*.cs").Sum(f => Regex.Count(Code(f), @"NotoDialog\.Ask\(\s*this,")));
    }

    [Fact]
    public void The_side_and_hide_on_deactivation_are_read_live_by_the_coordinator()
    {
        Assert.Matches(@"docked\.ChangeEdge\(edge\);[\s\S]*if \(now\)\s*\{\s*Redock\(\);", Body(Coordinator, "ChangeEdge"));
        Assert.Contains("HideOnDeactivation: HideOnDeactivation && !_pinned", Coordinator, StringComparison.Ordinal);
        Assert.DoesNotContain("bool hideOnDeactivation", Coordinator, StringComparison.Ordinal);
    }

    [Fact]
    public void Turning_the_hotkey_off_releases_it_and_on_registers_it_through_the_startup_path()
    {
        string apply = Body(App, "ApplyHotkeyEnabled");

        Assert.Matches(@"if \(!enabled\)\s*\{\s*HotkeyOf\(action\)\?\.Dispose\(\);\s*SetHotkeyOf\(action, null\);", apply);
        Assert.Matches(@"else if \(HotkeyOf\(action\) is null\)\s*\{\s*SetHotkeyOf\(action, StartHotkey\(settings, action, out refusal\)\);", apply);
        Assert.Contains("ShowHotkeyMessage(action, refusal);", apply, StringComparison.Ordinal);

        // A chord refused at launch is reported in Settings too, not only when it is turned on there: for each action.
        Assert.Contains("_hotkey = StartHotkey(settings, GlobalAction.ShowHide, out string? hotkeyRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("_newNoteHotkey = StartHotkey(settings, GlobalAction.NewNote, out string? newNoteRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("ShowHotkeyMessage(GlobalAction.ShowHide, hotkeyRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("ShowHotkeyMessage(GlobalAction.NewNote, newNoteRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("_changeSideHotkey = StartHotkey(settings, GlobalAction.ChangeSide, out string? changeSideRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("_keepOpenHotkey = StartHotkey(settings, GlobalAction.KeepOpen, out string? keepOpenRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("ShowHotkeyMessage(GlobalAction.ChangeSide, changeSideRefusal);", App, StringComparison.Ordinal);
        Assert.Contains("ShowHotkeyMessage(GlobalAction.KeepOpen, keepOpenRefusal);", App, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- the window, its lifetime and how it is reached

    [Fact]
    public void Nothing_of_settings_is_left_in_the_drawer()
    {
        // #386 (ADR-007, "The Settings window"): Settings is a window of its own, not the drawer's fourth surface. No
        // surface, no return state, no open or close of it, no Escape row for it, and no cross-surface closing of it.
        string drawer = string.Join('\n', Directory.EnumerateFiles(Windows, "MainWindow*.cs").Select(Code));

        foreach (string gone in new[] { "SettingsSurface", "_settingsReturn", "OpenSettings(", "CloseSettings(", "SettingsPage", "LeaveSettings", "WorkspaceSurface.Settings", "_hotkeyMessages", "OnSettingsBackRequested", "OnSettingsKeyDown" })
        {
            Assert.DoesNotContain(gone, drawer, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Settings", Enum.GetNames<Noto.Platform.Windows.WorkspaceSurface>());
        Assert.DoesNotContain("LeaveSettings", Enum.GetNames<Noto.Platform.Windows.EscapeAction>());
        Assert.DoesNotContain(MainXaml.Descendants(), e => e.Name.LocalName == "SettingsPage");
    }

    [Fact]
    public void Settings_is_reached_by_ctrl_comma_from_every_surface_the_header_and_the_tray()
    {
        // On the workspace root, as Ctrl+W is, so every surface reaches it wherever focus sits.
        Assert.Matches(@"new KeyboardAccelerator \{ Key = \(VirtualKey\)0xBC, Modifiers = VirtualKeyModifiers\.Control \}", Main);
        Assert.Contains("WorkspaceRoot.KeyboardAccelerators.Add(openSettings);", Main, StringComparison.Ordinal);

        // In both headers' More, last, after the separator every surface has.
        Assert.Matches(@"MenuItem\(""Settings""[^\n]*\n\s*menu\.ShowAt\(", Main);

        // The tray's Settings opens the window and nothing else: the drawer is not shown (ADR-014).
        Assert.Contains("new(TrayCommand.Settings, ", App, StringComparison.Ordinal);
        Assert.Matches(@"case TrayCommand\.Settings:\s*[^\n]*\n\s*OpenSettingsWindow\(\);\s*break;", App);
    }

    [Fact]
    public void Every_opener_goes_through_one_open_in_the_application()
    {
        Assert.Contains("internal event EventHandler? SettingsRequested;", Main, StringComparison.Ordinal);
        Assert.Contains("MenuItem(\"Settings\", \"Ctrl+,\", () => SettingsRequested?.Invoke(this, EventArgs.Empty))", Main, StringComparison.Ordinal);
        Assert.Matches(@"OnSettingsAccelerator\([^)]*\)\s*\{\s*args\.Handled = true;\s*SettingsRequested\?\.Invoke\(this, EventArgs\.Empty\);", Main);
        Assert.Contains("main.SettingsRequested += (_, _) => OpenSettingsWindow();", App, StringComparison.Ordinal);

        // The header and Ctrl+, reach it by the event; the tray by the call. Nothing else calls it, and nothing else makes the window.
        Assert.Equal(2, Regex.Count(App, @"\bOpenSettingsWindow\(\);"));
        Assert.Equal(1, Regex.Count(App, @"private void OpenSettingsWindow\(\)"));
        Assert.Equal(1, Regex.Count(string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code)), @"new SettingsWindow\("));
    }

    [Fact]
    public void Escape_in_the_settings_window_closes_it_unless_a_recording_takes_it_first()
    {
        string keys = Body(SettingsWindowCode, "OnKeyDown");

        Assert.Contains("if (e.Key != VirtualKey.Escape)", keys, StringComparison.Ordinal);
        Assert.Matches(@"e\.Handled = true;\s*if \(SettingsContent\.IsRecording\)\s*\{\s*SettingsContent\.CancelRecording\(\);\s*return;\s*\}\s*(//[^\n]*\n\s*)*HideKept\(\);", keys);
        Assert.Contains("SettingsContent.KeyDown += OnKeyDown;", SettingsWindowCode, StringComparison.Ordinal);

        // The stored Escape behaviour is the drawer's: it is never read here.
        Assert.DoesNotContain("Escape", Body(SettingsWindowCode, "OnKeyDown").Replace("VirtualKey.Escape", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_is_built_only_while_it_is_open_and_never_through_deferred_loading()
    {
        // Shown memory is already above its provisional budget (quality-gates.md): nothing of Settings exists until it
        // is opened, and it is released when its window is closed. The window is created lazily, in code, by the
        // application; the drawer never holds it. And no deferred loading (x:Load) under a Window: measured on the
        // frozen Release build, a static x:Load element under a Window is never realised (FindName returned null), and
        // the compiler's bound x:Load form calls a FindName a Window does not have. Neither may come back. Inside a
        // DataTemplate the bound form calls FindName on the template's own root (the note card's editor, ADR-016 §4),
        // which is allowed.
        Assert.DoesNotContain(MainXaml.Descendants(), e => e.Name.LocalName == "SettingsPage");
        Assert.DoesNotContain(
            MainXaml.Descendants().Where(e => !e.Ancestors().Any(a => a.Name.LocalName == "DataTemplate")).SelectMany(e => e.Attributes()),
            a => a.Name == X + "Load");
        Assert.DoesNotContain("FindName(", Main, StringComparison.Ordinal);
        Assert.DoesNotContain("XamlMarkupHelper", Main, StringComparison.Ordinal);
    }

    [Fact]
    public void The_window_is_created_once_lazily_and_a_second_open_focuses_it()
    {
        string open = Body(App, "OpenSettingsWindow");

        // Nothing at launch: the only construction is in the open, and the open reuses the window it has.
        Assert.Equal(1, Regex.Count(App, @"new SettingsWindow\("));
        Assert.Matches(@"if \(_settingsWindow is \{ IsShown: true \} open\)\s*\{[^}]*BringToForeground\(open\.Handle\);\s*open\.Activate\(\);\s*open\.FocusPages\(\);\s*return;\s*\}", open);

        // D3 (changed after the first build): a window hidden by its close is shown again, not made again, with the theme, the
        // stored values and the placement refreshed first.
        Assert.Matches(@"if \(_settingsWindow is \{ \} kept\)\s*\{[^}]*kept\.ApplyTheme\(ThemeFor\(_preferences\.Theme\)\);\s*kept\.Page\.Show\(_settings, _hotkeyMessages\);\s*PlaceSettingsWindow\(kept\);\s*kept\.Reveal\(\);", open);
        Assert.True(Index(open, "if (_settingsWindow is { } kept)") < Index(open, "new SettingsWindow("));

        // Remembered before it is shown, so a re-entrant open finds it; handed the page's events, once.
        Assert.True(Index(open, "_settingsWindow = window;") < Index(open, "window.Activate();"));
        Assert.Equal(1, Regex.Count(open, @"window\.Page\.Imported \+="));
        Assert.Equal(1, Regex.Count(open, @"window\.Page\.WelcomeRequested \+="));

        // Ignored while closing, and over an exclusive full-screen application, as a show is (ADR-007, #287).
        Assert.Contains("if (_closing || _settings is null || _window is null || _preferences is null)", open, StringComparison.Ordinal);
        Assert.Contains("WindowCoordinator.MayTakeActivation()", open, StringComparison.Ordinal);
        Assert.True(Index(open, "WindowCoordinator.MayTakeActivation()") < Index(open, "if (_settingsWindow is { IsShown: true } open)"));
    }

    [Fact]
    public void Closing_hides_the_window_never_ends_the_application_and_shutdown_really_closes_it()
    {
        // D3 (changed by the owner after the first build, which rebuilt the window on every open): the close is cancelled and
        // the window hidden, the instance kept. Only the shutdown paths really close it. Only the drawer's Closed ends the
        // process (ADR-014); hiding Settings changes what counts as shown and nothing more.
        string hidden = Body(App, "OnSettingsWindowHidden");
        Assert.Contains("TrimWhenHidden();", hidden, StringComparison.Ordinal);

        foreach (string ends in new[] { "ProcessEnd", "Exit(", "Quit(", "ReleaseResources" })
        {
            Assert.DoesNotContain(ends, hidden + SettingsWindowCode, StringComparison.Ordinal);
        }

        Assert.Equal(1, Regex.Count(App, @"ProcessEnd\.Now\("));
        Assert.True(Index(App, "_window.Closed += (_, _) =>") < Index(App, "ProcessEnd.Now(0);"));
        Assert.DoesNotContain("OnSettingsWindowClosed", App, StringComparison.Ordinal);

        // The reference is set by the first open and by the shutdown that really closes the window; nowhere else.
        Assert.Equal(2, Regex.Count(App, @"_settingsWindow = "));
        string release = Body(App, "ReleaseResources");
        Assert.Matches(@"if \(_settingsWindow is \{ \} settings && settings\.DispatcherQueue\.HasThreadAccess\)\s*\{\s*_settingsWindow = null;\s*try\s*\{\s*settings\.End\(\);", release);
        Assert.True(Index(release, "settings.End();") < Index(release, "_tray?.Dispose();"));
        Assert.Contains("_settingsWindow?.MarkEnding();", Body(App, "BeginShutdownOnce"), StringComparison.Ordinal);

        // The close is cancelled unless the application is ending; a recorder still listening gives its chord back first;
        // the window is hidden, and the size kept for the next show.
        string closing = Body(SettingsWindowCode, "OnClosing");
        Assert.True(Index(closing, "SettingsContent.CancelRecording();") < Index(closing, "if (_ending)"));
        Assert.Matches(@"if \(_ending\)\s*\{\s*return;\s*\}\s*(//[^\n]*\n\s*)*e\.Cancel = true;", closing);
        Assert.True(Index(closing, "e.Cancel = true;") < Index(closing, "HideKept();"));
        string hide = Body(SettingsWindowCode, "HideKept");
        Assert.True(Index(hide, "AppWindow.Hide();") < Index(hide, "Hidden?.Invoke(this, EventArgs.Empty);"));

        // Close() from code destroys the window without raising AppWindow.Closing: only the application's end may call it.
        Assert.Equal(1, Regex.Count(SettingsWindowCode, @"(?<![\w.])Close\(\);"));
        Assert.Contains("private (double Width, double Height)? _size;", SettingsWindowCode, StringComparison.Ordinal);
        Assert.Contains("internal void MarkEnding() => _ending = true;", SettingsWindowCode, StringComparison.Ordinal);
        Assert.Contains("AppWindow.Show();", Body(SettingsWindowCode, "Reveal"), StringComparison.Ordinal);
        Assert.DoesNotContain("Write(", SettingsWindowCode, StringComparison.Ordinal);
        Assert.DoesNotContain("SettingKey", SettingsWindowCode, StringComparison.Ordinal);
    }

    [Fact]
    public void The_window_is_a_normal_one_with_a_title_that_is_not_the_drawers()
    {
        // D7: Windows' own title bar and a solid background. None of the drawer's frame, backdrop or dock code.
        foreach (string drawerOnly in new[] { "TransparentBackdrop", "SystemBackdrop", "ExtendsContentIntoTitleBar", "SetBorderAndTitleBar", "IsTitleBarVisible", "DockedWindow", "WindowDocking", "IsAlwaysOnTop = true", "Maximizable", "Minimizable", "IsResizable", "SetPresenter", "FullScreen", "Compact" })
        {
            Assert.DoesNotContain(drawerOnly, SettingsWindowCode, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(SettingsWindowXaml.Descendants(), e => e.Name.LocalName.Contains("Backdrop", StringComparison.Ordinal));
        Assert.DoesNotContain(SettingsWindowXaml.Root!.Attributes(), a => a.Name.LocalName.Contains("Backdrop", StringComparison.Ordinal));

        // The harness picks the drawer by the exact title "Noto"; this window's must differ, and say what it is.
        string title = (string)SettingsWindowXaml.Root!.Attribute("Title")!;
        Assert.Equal("Noto Settings", title);
        Assert.NotEqual((string)MainXaml.Root!.Attribute("Title")!, title);

        // The page is its only content, its background a token (ADR-011 rule 1), and it takes the Noto icon.
        XElement content = Assert.Single(SettingsWindowXaml.Root!.Elements());
        Assert.Equal("SettingsPage", content.Name.LocalName);
        Assert.Equal("{ThemeResource SurfaceSidebarBrush}", (string?)Named(PageXaml, "SettingsLayout").Attribute("Background"));
        Assert.Contains("AppWindow.SetIcon(icon);", SettingsWindowCode, StringComparison.Ordinal);
        Assert.Contains("\"Noto.ico\"", SettingsWindowCode, StringComparison.Ordinal);
    }

    [Fact]
    public void The_recorders_owner_is_the_settings_window()
    {
        // RecorderKeyboard reports only while its owner is the foreground window (F17): the Settings window is it now.
        string observe = Body(App, "ObserveRecorderKeys");
        Assert.Matches(@"if \(_settingsWindow is not \{ \} settings\)\s*\{\s*return null;\s*\}\s*return RecorderKeyboard\.Start\(settings\.Handle,", observe);
        Assert.DoesNotContain("_windowHandle", observe, StringComparison.Ordinal);

        // Losing activation or closing the window cancels it, so a chord is never left suspended.
        Assert.Matches(@"if \(!active\)\s*\{\s*SettingsContent\.CancelRecording\(\);", Body(SettingsWindowCode, "OnActivated"));
    }

    [Fact]
    public void Pickers_and_dialogs_are_owned_by_the_settings_window_while_it_is_the_one_in_front()
    {
        // The portability pickers and the theme file picker take their owner from one function (#386), which is the
        // Settings window while it is in front, else the drawer.
        Assert.Equal(2, Regex.Count(App, @"\bOwnerWindow,|, OwnerWindow\)"));
        Assert.Matches(@"_settingsWindow is \{ \} settings && SettingsInFront\(\) \? WindowNative\.GetWindowHandle\(settings\)\s*: _window is null \? 0\s*: WindowNative\.GetWindowHandle\(_window\)", App);
    }

    [Fact]
    public void Noto_in_front_is_the_drawer_or_the_settings_window_and_an_open_settings_counts_as_shown()
    {
        // The recorder guard and the toggle read the one meaning of "in front" (F17: a press of the show/hide chord
        // while recording must not hide the drawer, whichever of Noto's windows is being recorded in).
        Assert.Contains("_windowHandle is not null && WorkspaceToggle.NotoInFront(WindowActivation.PresenceOf(_windowHandle), SettingsInFront());", App, StringComparison.Ordinal);
        Assert.Contains("(_hotkeySuspended || messageTime - _hotkeyResumedAt <= 0) && NotoInFront()", Body(App, "OnHotkeyPressed"), StringComparison.Ordinal);
        Assert.Contains("CompanionInFront = SettingsInFront,", App, StringComparison.Ordinal);
        Assert.Contains("CompanionInFront: CompanionInFront()", Coordinator, StringComparison.Ordinal);

        // D6: a SHOWN Settings window is Noto shown for the memory trim and the Open Bar (a hidden one is not); Hot Side reads neither.
        Assert.Contains("_settingsWindow is not { IsShown: true } && WindowActivation.PresenceOf(_windowHandle) == WorkspacePresence.Hidden", App, StringComparison.Ordinal);
        Assert.Contains("internal bool IsShown => AppWindow.IsVisible;", SettingsWindowCode, StringComparison.Ordinal);
        Assert.Contains("bool hidden = _settingsWindow is not { IsShown: true } && WindowActivation.PresenceOf(_windowHandle) is WorkspacePresence.Hidden or WorkspacePresence.Minimized;", App, StringComparison.Ordinal);
        Assert.DoesNotContain("_settingsWindow", Body(App, "ApplyEdgeReveal"), StringComparison.Ordinal);

        // Hiding it gives the trim and the bar back; showing it takes the bar away.
        string closed = Body(App, "OnSettingsWindowHidden");
        Assert.Contains("TrimWhenHidden();", closed, StringComparison.Ordinal);
        Assert.Contains("ApplyOpenBar(_preferences);", closed, StringComparison.Ordinal);
        Assert.Contains("ApplyOpenBar(_preferences);", Body(App, "OpenSettingsWindow"), StringComparison.Ordinal);
        Assert.Contains("window.Hidden += (_, _) => OnSettingsWindowHidden();", Body(App, "OpenSettingsWindow"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_tour_opens_in_the_drawer_and_settings_stays_open()
    {
        string tour = Body(App, "ShowWelcomeInDrawer");

        Assert.Matches(@"if \(ActivateFromTray\(Environment\.TickCount, ""welcome""\) != WorkspaceAction\.Dropped\)\s*\{\s*_main\?\.OpenWelcome\(\);", tour);
        Assert.DoesNotContain("_settingsWindow", tour, StringComparison.Ordinal);
        Assert.Contains("window.Page.WelcomeRequested += (_, _) => ShowWelcomeInDrawer();", App, StringComparison.Ordinal);
        Assert.Contains("window.Page.Imported += (_, _) => _main?.RefreshAfterImport();", App, StringComparison.Ordinal);
    }

    [Fact]
    public void The_window_is_placed_clear_of_the_drawer_by_the_pure_function_and_raised_only_as_the_fallback()
    {
        string place = Body(App, "PlaceSettingsWindow");

        Assert.Contains("SettingsWindowPlacement.Place(", place, StringComparison.Ordinal);
        Assert.Contains("monitor.DockAreaPlacement(docked.Edge, docked.Reserved)", place, StringComparison.Ordinal);
        Assert.Contains("DisplayMonitors.ForWindow(_windowHandle)", place, StringComparison.Ordinal);

        // Raised above the topmost drawer only while active, and only where the placement says it cannot be kept clear.
        string activated = Body(SettingsWindowCode, "OnActivated");
        Assert.Matches(@"if \(_raiseWhileActive && AppWindow\.Presenter is OverlappedPresenter presenter\)\s*\{\s*presenter\.IsAlwaysOnTop = active;", activated);
        Assert.Contains("_raiseWhileActive = place.RaiseWhileActive;", SettingsWindowCode, StringComparison.Ordinal);
    }

    [Fact]
    public void Ctrl_comma_inside_the_editor_is_handed_to_the_same_accelerator_and_nothing_else_is()
    {
        // Measured: the editor's TextBox marks Ctrl+, handled in its own KeyDown, so with focus in it the root's
        // accelerator never ran. The editor host's accelerator pass, which runs before that KeyDown, hands exactly that
        // chord to the window root's accelerators: no second shortcut, no second way into OpenSettings, no other key
        // taken from the editor. What it does at run time is Invoke-Settings.ps1 case 1's and Invoke-NoteStack.ps1
        // case 9's to prove.
        Match accelerator = Regex.Match(Main, @"new KeyboardAccelerator \{ Key = (?<key>\(VirtualKey\)0x[0-9A-F]+), Modifiers = (?<modifiers>VirtualKeyModifiers\.\w+) \};\s*openSettings\.Invoked \+= OnSettingsAccelerator;\s*WorkspaceRoot\.KeyboardAccelerators\.Add\(openSettings\);");
        Assert.True(accelerator.Success, "The root's Settings accelerator is not where it was.");

        // The window's content is WorkspaceRoot, so the host's XamlRoot.Content is the element holding that accelerator.
        Assert.Equal("WorkspaceRoot", (string?)MainXaml.Root!.Elements().Single().Attribute(X + "Name"));

        string key = Regex.Escape(accelerator.Groups["key"].Value);
        string modifiers = Regex.Escape(accelerator.Groups["modifiers"].Value);
        string host = Code(Path.Join(Windows, "NoteEditorHost.xaml.cs"));
        Assert.Matches(
            @"InitializeComponent\(\);\s*NoteEditor\.ProcessKeyboardAccelerators \+= \(_, args\) =>\s*\{\s*if \(HandedOn\(args\.Key, args\.Modifiers\) && XamlRoot\?\.Content is UIElement root\)\s*\{\s*root\.TryInvokeKeyboardAccelerator\(args\);\s*\}\s*\};",
            host);

        // Exactly the window's chords the edit control would keep: Settings, Search and the note text's size (F13).
        Assert.Matches(
            $@"\(modifiers == {modifiers} && key is {key} or VirtualKey\.F or \(VirtualKey\)0xBB or \(VirtualKey\)0xBD or VirtualKey\.Add or VirtualKey\.Subtract\)\s*\|\| \(modifiers == \(VirtualKeyModifiers\.Control \| VirtualKeyModifiers\.Shift\) && key == \(VirtualKey\)0xBB\);",
            host);

        // Wired once, to the editor itself; nothing else redirects or invokes accelerators.
        string code = string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code));
        Assert.Equal(1, Regex.Count(code, @"\.ProcessKeyboardAccelerators \+="));
        Assert.Equal(1, Regex.Count(code, @"TryInvokeKeyboardAccelerator\("));

        // Still one way in: More's Settings and the root accelerator's handler raise one event, which App opens the window for.
        Assert.Equal(2, Regex.Count(Main, @"SettingsRequested\?\.Invoke\(this, EventArgs\.Empty\)"));
    }

    private static int Index(string text, string value)
    {
        int index = text.IndexOf(value, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Not found: {value}");
        return index;
    }

    [Fact]
    public void One_click_opens_only_from_a_row_and_never_twice()
    {
        // Folders: one click or two, as the setting says (J7, C4), never both.
        Assert.Contains("if (SingleClickOpen && IsOnRow<FolderListItem>(e))", Body(Main, "OnFolderListTapped"), StringComparison.Ordinal);
        Assert.Contains("if (!SingleClickOpen)", Body(Main, "OnFolderListDoubleTapped"), StringComparison.Ordinal);
        Assert.Contains("(e.OriginalSource as FrameworkElement)?.DataContext is TItem", Main, StringComparison.Ordinal);

        // Cards are edited in place, not opened (ADR-016 §6): one click on a card that is not editing edits it, whatever
        // the setting; a click in the editor is the editor's. A note card has no double click (#339,
        // NoteStackGuardTests), and never the framework's double tap.
        Assert.Contains("CardOf(e.OriginalSource) is { IsEditing: false } card", Body(Main, "OnNoteListTapped"), StringComparison.Ordinal);
        Assert.DoesNotContain("SingleClickOpen", Body(Main, "OnNoteListTapped"), StringComparison.Ordinal);
        Assert.Null(MainXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "NoteList").Attribute("DoubleTapped"));
    }

    [Fact]
    public void The_second_click_of_a_double_click_that_entered_a_folder_edits_no_card()
    {
        // Measured (the settings harness, case 7): with one click entering, the second click of a double click is not a
        // double tap on the folder list, which is gone, but a tap on the stack, on whatever card is under the pointer.
        Assert.Matches(@"_enteredByClickAt = Environment\.TickCount64;\s*EnterSelectedFolder\(\);", Body(Main, "OnFolderListTapped"));

        string tapped = Body(Main, "OnNoteListTapped");
        Assert.Matches(@"if \(Environment\.TickCount64 - _enteredByClickAt <= _system\.DoubleClickTime\)\s*\{\s*e\.Handled = true;\s*return;\s*\}", tapped);
        Assert.True(Index(tapped, "_system.DoubleClickTime") < Index(tapped, "EditCard("), "A card is edited before the double click is refused.");
    }

    [Fact]
    public void Where_a_new_note_goes_is_chosen_in_general_and_every_way_of_making_a_note_follows_it()
    {
        // #188 (B5, J8): one row in General, listing each placement once by its member name, shown and written through
        // the typed preferences like its neighbours.
        XElement box = Named(PageXaml, "NewNotePlacementSetting");
        Assert.Equal(["Bottom", "Top", "AboveSelected", "BelowSelected"], box.Elements().Select(i => (string?)i.Attribute("Tag")));
        Assert.Equal(["At the bottom", "At the top", "Above the selected note", "Below the selected note"], box.Elements().Select(i => (string?)i.Attribute("Content")));
        Assert.Equal("Where new notes go", (string?)box.Attribute("AutomationProperties.Name"));
        Assert.Equal("OnNewNotePlacementChanged", (string?)box.Attribute("SelectionChanged"));
        Assert.Contains(box.Ancestors(), a => a.Elements().Any(h => (string?)h.Attribute("AutomationProperties.HeadingLevel") == "Level2" && (string?)h.Attribute("Text") == "General"));
        Assert.Contains("Select(NewNotePlacementSetting, preferences.NewNotePlacement.ToString());", Body(Page, "ShowStored"), StringComparison.Ordinal);
        Assert.Contains("p.SetNewNotePlacement(Selected<NewNotePlacement>(NewNotePlacementSetting))", Page, StringComparison.Ordinal);

        // One place makes a note, and it passes the setting on: Ctrl+N, the + button, the card menu, and the new-note and
        // clipboard shortcuts (the tray's included, NewNoteFromShortcut) all reach it, and nothing else creates a note.
        string window = string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code));
        Assert.Equal(1, Regex.Count(window, @"_stack\.Create\("));
        Assert.DoesNotContain("new CreateNote(", window, StringComparison.Ordinal);
        Assert.Contains("_stack.Create(NewNotePlacement, selected, content, NewNoteMode, NewNoteColor);", Body(Main, "CreateNoteInOpenFolder"), StringComparison.Ordinal);
        Assert.Contains("CreateNoteInOpenFolder();", Body(Main, "OnCreateNoteAccelerator"), StringComparison.Ordinal);
        Assert.Contains("private void OnNewNoteClick(object sender, RoutedEventArgs e) => CreateNoteInOpenFolder();", Main, StringComparison.Ordinal);
        Assert.Contains("MenuItem(\"New note\", \"Ctrl+N\", () => CreateNoteInOpenFolder())", Main, StringComparison.Ordinal);
        Assert.Contains("CreateNoteInOpenFolder(content);", Body(Code(Path.Join(Windows, "MainWindow.NewNoteShortcut.cs")), "NewNoteFromShortcut"), StringComparison.Ordinal);

        // The session hands the placement to the command, and the command's handler decides through the one rule.
        Assert.Contains("new CreateNote(folder, content, placement, selected, mode, colorKey)", Code(SourcePath("src", "Noto.UseCases", "Workspace", "NoteStackSession.cs")), StringComparison.Ordinal);
        Assert.Contains("NewNotePlacementRule.Resolve(command.Placement, command.Selected,", Code(SourcePath("src", "Noto.UseCases", "Notes", "CreateNote.cs")), StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- structure and accessibility

    [Fact]
    public void The_page_has_the_approved_ids_its_titles_and_its_sections_in_order()
    {
        string[] ids =
        [
            "SettingsNav", "LaunchAtLoginSetting", "HideOnDeactivationSetting", "SingleClickSetting", "OpenLastFolderSetting", "NewNotePlacementSetting", "NewNoteModeSetting", "AskFolderSetting", "SideSetting",
            "EscapeSetting", "HotSideSetting", "DragRevealSetting", "OpenBarSetting", "OpenBarDropSetting", "NotificationIconSetting", "ThemeSetting", "NoteColorStyleSetting", "NewNoteColorSetting", "ColorChipsSetting", "HotkeyEnabledSetting", "HotkeyMessage", "CtrlEnterHidesSetting", "RevealDataFolderButton", "PictureBackgroundSetting", "PictureMarginsSetting", "PictureShapeSetting", "PictureFooterSetting", "ShowWelcomeButton", "CopyVersionButton", "OpenLogsButton",
        ];
        var names = PageXaml.Descendants().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>().ToHashSet();

        var missing = ids.Where(id => !names.Contains(id)).ToList();
        Assert.True(missing.Count == 0, "Missing ids: " + string.Join(", ", missing));

        var headings = PageXaml.Descendants().Where(e => e.Attribute("AutomationProperties.HeadingLevel") is not null).ToList();
        // No title row and no Back button (#386): the window's title bar names it, and each page has one level-2 title; the
        // groups a page holds are level-3 captions (each page: a caption over every group of cards).
        Assert.DoesNotContain(headings, h => (string?)h.Attribute("AutomationProperties.HeadingLevel") == "Level1");
        Assert.DoesNotContain("SettingsBackButton", names);
        Assert.Equal(["General", "Sidebar", "Appearance", "Editor", "Shortcuts", "Data", "About"], headings.Where(h => (string?)h.Attribute("AutomationProperties.HeadingLevel") == "Level2").Select(h => (string?)h.Attribute("Text")));
        Assert.Equal(
            ["Startup", "Opening notes", "New notes", "Position and keys", "Screen edge", "Open Bar", "Notification area", "Colours and theme", "Note colours", "Note text", "Editing", "Importing", "Show and hide Noto", "Notes and search", "The window", "Your notes", "Automatic backup", "Restore, export and import", "Export pictures", "Getting started", "Version and logs"],
            headings.Where(h => (string?)h.Attribute("AutomationProperties.HeadingLevel") == "Level3").Select(h => (string?)h.Attribute("Text")));

        // Messages announce themselves; the text is the name.
        foreach (string message in new[] { "HotkeyMessage", "SettingsNoticeText" })
        {
            XElement element = Named(PageXaml, message);
            Assert.Equal("Assertive", (string?)element.Attribute("AutomationProperties.LiveSetting"));
            Assert.Null(element.Attribute("AutomationProperties.Name"));
        }
    }

    [Fact]
    public void Every_setting_is_one_row_with_its_control_centred_at_the_right_edge()
    {
        // One layout for every setting, so the controls of every group line up in one column at the right: each group
        // holds only rows, spaced alike; each row is the shared row style over a stretching text column and an Auto
        // control column; the control column holds one control, right-aligned and centred, by attribute or its style.
        var styles = XDocument.Load(SourcePath("src", "Noto.UI", "Styles", "Settings.xaml")).Descendants()
            .Where(e => e.Name.LocalName == "Style" && e.Attribute(X + "Key") is not null)
            .ToDictionary(e => (string)e.Attribute(X + "Key")!);
        XElement scroll = Named(PageXaml, "SettingsScroll");
        var groups = scroll.Descendants().Where(e => (string?)e.Attribute("Style") == "{StaticResource SettingsCardGroupStyle}").ToList();
        var rows = scroll.Descendants().Where(e => e.Name.LocalName == "Grid").ToList();
        var failures = new List<string>();

        // 21 groups of cards, each a plain stack of rows and nothing else; the stack's gap is the card gap (GapCard) and
        // it has no fill, border or padding of its own: the cards are the rows.
        Assert.Equal(21, groups.Count);
        Assert.All(groups, panel =>
        {
            Assert.Equal("StackPanel", panel.Name.LocalName);
            Assert.All(panel.Elements(), e => Assert.Equal("Grid", e.Name.LocalName));
            Assert.Equal(["Style"], panel.Attributes().Where(a => !a.IsNamespaceDeclaration).Select(a => a.Name.LocalName));
        });
        Assert.Equal(["Spacing"], styles["SettingsCardGroupStyle"].Elements().Select(s => (string?)s.Attribute("Property")));
        Assert.Equal("{StaticResource GapCard}", (string?)styles["SettingsCardGroupStyle"].Elements().Single().Attribute("Value"));

        // The settings (the note colour style, #191; the note font and text size, F13, and its line height and
        // paragraph spacing, #234; automatic backups, F15, and how often, #199; the formatting toolbar, F8; pasting
        // code as a code block, D39 (#187); the new-note shortcut and its recorder, F17; the clipboard's, F18;
        // Search's, F21; where a new note goes, #188, and what it is, #195; change side's and keep open's, #198), the
        // Data group's Back up, Restore, Export, Import and their progress line (ADR-020), Help's Welcome tour
        // (ADR-021), opening the last folder at start (#193), and file links and the two Importing choices (#196), Hot
        // Side and drag to reveal (#185), the Open Bar and its drop (#185 part 2), the backup folder (#233), moving
        // imported files to the Windows Recycle Bin (#267), asking which folder for a note from a shortcut (#243),
        // moving a checked task to the bottom (#244), the new note colour and the colour chips (#245), Export pictures' four
        // (#254), Ctrl+Enter to hide Noto (#255), the colour copy format (#257), Help's About Noto and Logs (#315), the theme
        // file (#269), and the notification-area icon (TR1).
        Assert.Equal(63, rows.Count);

        foreach (XElement row in rows)
        {
            var columns = row.Descendants().Where(e => e.Name.LocalName == "ColumnDefinition").Select(c => (string?)c.Attribute("Width"));
            var controls = row.Elements().Where(e => (string?)e.Attribute("Grid.Column") == "1").ToList();
            XElement? control = controls.Count == 1 ? controls[0] : null;

            if ((string?)row.Attribute("Style") != "{StaticResource SettingRowStyle}" || !columns.SequenceEqual(["*", "Auto"]) || control is null)
            {
                failures.Add($"row {rows.IndexOf(row)} is not a two-column setting row with one control");
                continue;
            }

            string name = (string?)control.Attribute(X + "Name") ?? control.Name.LocalName;

            if (control.Name.LocalName is not ("ToggleSwitch" or "ComboBox" or "Button")
                || Effective(control, "HorizontalAlignment") != "Right"
                || Effective(control, "VerticalAlignment") != "Center")
            {
                failures.Add($"{name} is not a control centred at the row's right edge");
            }
        }

        // Every switch and every choice on the page is such a row's control; none is left stacked under its label.
        failures.AddRange(PageXaml.Descendants()
            .Where(e => e.Name.LocalName is "ToggleSwitch" or "ComboBox")
            .Where(e => e.Parent?.Name.LocalName != "Grid" || (string?)e.Attribute("Grid.Column") != "1")
            .Select(e => $"{(string?)e.Attribute(X + "Name")} is outside a row's control column"));

        // A switch shows its state in words, On or Off (D15), through the one shared style; its name is still the setting's,
        // set on each switch, so the words are not read as a second name.
        Assert.Contains(styles["SettingToggleSwitchStyle"].Elements(), s => (string?)s.Attribute("Property") == "OnContent" && (string?)s.Attribute("Value") == "On");
        Assert.Contains(styles["SettingToggleSwitchStyle"].Elements(), s => (string?)s.Attribute("Property") == "OffContent" && (string?)s.Attribute("Value") == "Off");
        Assert.All(
            PageXaml.Descendants().Where(e => e.Name.LocalName == "ToggleSwitch"),
            t =>
            {
                Assert.Equal("{StaticResource SettingToggleSwitchStyle}", (string?)t.Attribute("Style"));
                Assert.Null(t.Attribute("OnContent"));
                Assert.Null(t.Attribute("OffContent"));
                Assert.False(string.IsNullOrWhiteSpace((string?)t.Attribute("AutomationProperties.Name")));
            });

        Assert.True(failures.Count == 0, string.Join("; ", failures));

        string? Effective(XElement control, string property)
        {
            if ((string?)control.Attribute(property) is string set)
            {
                return set;
            }

            string? key = Regex.Match((string?)control.Attribute("Style") ?? string.Empty, @"^\{StaticResource (\w+)\}$").Groups[1].Value;

            return styles.TryGetValue(key, out XElement? style)
                ? style.Elements().Where(s => (string?)s.Attribute("Property") == property).Select(s => (string?)s.Attribute("Value")).FirstOrDefault()
                : null;
        }
    }

    [Fact]
    public void How_often_to_back_up_offers_a_day_and_sidenotes_three_intervals_and_is_off_while_automatic_backup_is()
    {
        // #199 (I8, J38): the row follows Back up automatically, a choice per BackupFrequency member, named for what it
        // sets; shown as stored, written through its one setter, and off while automatic backup is off, as a shortcut's
        // recorder is while its shortcut is. A change is applied at once by the owner (the test above).
        XElement toggle = Named(PageXaml, "AutomaticBackupSetting");
        XElement choice = Named(PageXaml, "BackupFrequencySetting");
        var rows = toggle.Parent!.Parent!.Elements().ToList();

        Assert.Equal(rows.IndexOf(toggle.Parent!) + 1, rows.IndexOf(choice.Parent!));
        Assert.Equal("ComboBox", choice.Name.LocalName);
        Assert.Equal("How often to back up automatically", (string?)choice.Attribute("AutomationProperties.Name"));
        Assert.Equal(
            [("Every day", "Daily"), ("Every 45 minutes", "Every45Minutes"), ("Every 30 minutes", "Every30Minutes"), ("Every 15 minutes", "Every15Minutes")],
            choice.Elements().Select(i => ((string)i.Attribute("Content")!, (string)i.Attribute("Tag")!)));
        Assert.Equal(Enum.GetNames<Noto.Core.Portability.BackupFrequency>(), choice.Elements().Select(i => (string)i.Attribute("Tag")!));

        string shown = Body(Page, "ShowStored");
        Assert.Contains("Select(BackupFrequencySetting, preferences.BackupFrequency.ToString());", shown, StringComparison.Ordinal);
        Assert.Contains("BackupFrequencySetting.IsEnabled = preferences.AutomaticBackups;", shown, StringComparison.Ordinal);
        Assert.Contains("BackupFrequencySetting.IsEnabled = _context.Preferences.AutomaticBackups;", Body(Page, "OnAutomaticBackupToggled"), StringComparison.Ordinal);
        Assert.Contains("p.SetBackupFrequency(Selected<BackupFrequency>(BackupFrequencySetting))", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void The_backup_folder_is_chosen_with_a_folder_picker_and_can_be_set_back_to_the_default()
    {
        // #233 (I11, J39): the row follows How often; the path (or the default, in words) is its description, Change...
        // picks a folder, a folder inside the data folder is refused before anything is written, and Use the default
        // shows only while a folder is chosen, handing focus to Change... as it goes. Both write through the one setter;
        // the owner reads the new folder at once (the first test).
        XElement frequency = Named(PageXaml, "BackupFrequencySetting");
        XElement change = Named(PageXaml, "BackupFolderButton");
        XElement reset = Named(PageXaml, "DefaultBackupFolderButton");
        var rows = frequency.Parent!.Parent!.Elements().ToList();

        Assert.Equal(rows.IndexOf(frequency.Parent!) + 1, rows.IndexOf(change.Parent!));
        Assert.Equal("Change the backup folder", (string?)change.Attribute("AutomationProperties.Name"));
        Assert.Equal("OnBackupFolderClick", (string?)change.Attribute("Click"));
        Assert.Same(change.Parent, reset.Parent!.Parent);
        Assert.Equal("Collapsed", (string?)reset.Attribute("Visibility"));
        Assert.Equal("Back up into Noto's data folder", (string?)reset.Attribute("AutomationProperties.Name"));
        Assert.Equal("{StaticResource SettingDescriptionStyle}", (string?)Named(PageXaml, "BackupFolderText").Attribute("Style"));

        Assert.Contains("ShowBackupFolder(preferences.BackupFolder);", Body(Page, "ShowStored"), StringComparison.Ordinal);
        string shown = Body(Page, "ShowBackupFolder");
        Assert.Contains("BackupFolderText.Text = chosen ? folder : \"In Noto's data folder\";", shown, StringComparison.Ordinal);
        Assert.Contains("DefaultBackupFolderButton.Visibility = chosen ? Visibility.Visible : Visibility.Collapsed;", shown, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(BackupFolderButton,", shown, StringComparison.Ordinal);

        string pick = Body(Page, "OnBackupFolderClick");
        int picked = pick.IndexOf("await _context.Portability.PickFolder()", StringComparison.Ordinal);
        int checkedAt = pick.IndexOf("_context.Portability.BackupFolderFor(picked) is not { } folder", StringComparison.Ordinal);
        int written = pick.IndexOf("Write(p => p.SetBackupFolder(folder));", StringComparison.Ordinal);
        Assert.True(picked > 0 && picked < checkedAt && checkedAt < written, $"picked {picked}, checked {checkedAt}, written {written}");

        string reverted = Body(Page, "OnDefaultBackupFolderClick");
        Assert.Contains("Write(p => p.SetBackupFolder(AutomaticBackups.DefaultFolder));", reverted, StringComparison.Ordinal);
        Assert.Contains("_ = BackupFolderButton.Focus(FocusState.Programmatic);", reverted, StringComparison.Ordinal);
    }

    [Fact]
    public void Moving_imported_files_to_the_windows_recycle_bin_is_a_switch_after_the_importing_choices_off_by_default()
    {
        // #267 (J29): the row follows When you drop a text file into a note, in Importing; it names Windows' Recycle Bin,
        // never Noto's own; one setter writes it, the stored value is shown, and the drop reads it at once (the first test)
        // and from the first frame.
        XElement texts = Named(PageXaml, "TextFileDropSetting");
        XElement toggle = Named(PageXaml, "RecycleImportedFilesSetting");
        var rows = texts.Parent!.Parent!.Elements().ToList();

        Assert.Equal(rows.IndexOf(texts.Parent!) + 1, rows.IndexOf(toggle.Parent!));
        Assert.Equal("ToggleSwitch", toggle.Name.LocalName);
        Assert.Equal("Move imported files to the Windows Recycle Bin", (string?)toggle.Attribute("AutomationProperties.Name"));
        Assert.Equal("OnRecycleImportedFilesToggled", (string?)toggle.Attribute("Toggled"));
        Assert.Contains("Windows Recycle Bin", toggle.Parent!.Descendants().Select(e => (string?)e.Attribute("Text")).OfType<string>().First(), StringComparison.Ordinal);

        Assert.Contains("RecycleImportedFilesSetting.IsOn = preferences.RecycleImportedFiles;", Body(Page, "ShowStored"), StringComparison.Ordinal);
        Assert.Contains("Write(p => p.SetRecycleImportedFiles(RecycleImportedFilesSetting.IsOn));", Page, StringComparison.Ordinal);
        Assert.Contains("RecyclesImportedFiles = preferences.RecycleImportedFiles,", App, StringComparison.Ordinal);
        Assert.Matches(@"ImportingRecycleFiles =\s*new\(""importing\.recycle-files"", false\);", Code(SourcePath("src", "Noto.Core", "Settings", "SettingKeys.cs")));
    }

    [Fact]
    public void Export_pictures_offers_background_margins_shape_and_footer_each_read_at_the_next_export()
    {
        // #254 (I4, J31-J34): its own group after Data, one row per setting, a choice per member in member order, named
        // for what it sets; shown as stored and written through its one setter. The owner hands all four to the window,
        // which reads them when it makes the next picture (the owners test above).
        XElement heading = PageXaml.Descendants().Single(e => (string?)e.Attribute("Text") == "Export pictures" && e.Attribute("AutomationProperties.HeadingLevel") is not null);
        var settings = heading.ElementsAfterSelf().First().Descendants().Where(e => e.Name.LocalName is "ComboBox" or "ToggleSwitch").Select(e => (string?)e.Attribute(X + "Name")).ToList();
        Assert.Equal(["PictureBackgroundSetting", "PictureMarginsSetting", "PictureShapeSetting", "PictureFooterSetting"], settings);

        (string Box, string[] Tags, string[] Shown, string Name, Type Members)[] choices =
        [
            ("PictureBackgroundSetting", ["NoteColor", "Transparent"], ["The note's colour", "Transparent"], "Picture background", typeof(Noto.Core.Images.PictureBackground)),
            ("PictureMarginsSetting", ["None", "Small", "Large"], ["None", "Small", "Large"], "Picture margins", typeof(Noto.Core.Images.PictureMargins)),
            ("PictureShapeSetting", ["Fit", "Square", "FourByThree", "SixteenByNine"], ["Fit the note", "Square", "4:3", "16:9"], "Picture shape", typeof(Noto.Core.Images.PictureShape)),
        ];

        string shown = Body(Page, "ShowStored");
        foreach (var (box, tags, labels, name, members) in choices)
        {
            XElement choice = Named(PageXaml, box);
            Assert.Equal(tags, choice.Elements().Select(i => (string)i.Attribute("Tag")!));
            Assert.Equal(Enum.GetNames(members), tags);
            Assert.Equal(labels, choice.Elements().Select(i => (string)i.Attribute("Content")!));
            Assert.Equal(name, (string?)choice.Attribute("AutomationProperties.Name"));
            string member = box.Replace("Setting", string.Empty, StringComparison.Ordinal).Replace("Picture", string.Empty, StringComparison.Ordinal);
            Assert.Contains($"Select({box}, export.{member}.ToString());", shown, StringComparison.Ordinal);
            Assert.Contains($"p.SetPicture{member}(Selected<Picture{member}>({box}))", Page, StringComparison.Ordinal);
        }

        Assert.Equal("Show a footer on pictures", (string?)Named(PageXaml, "PictureFooterSetting").Attribute("AutomationProperties.Name"));
        Assert.Contains("PictureFooterSetting.IsOn = export.Footer;", shown, StringComparison.Ordinal);
        Assert.Contains("p.SetPictureFooter(PictureFooterSetting.IsOn)", Page, StringComparison.Ordinal);
        Assert.Contains("main.PictureExport = preferences.PictureExport;", App, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_leaves_room_for_its_scroll_bar_and_its_controls_are_rounded_as_their_groups_are()
    {
        // #144. The scroll bar overlays its viewer's content, so the viewer pads its content by the bar's width. A
        // choice never changes width when it opens (WinUI shrinks a content-sized ComboBox and opens its list against
        // the moved field). Every control in a group takes the group's radius, through a template that honours it.
        // What this looks like and where the list opens is Invoke-Settings.ps1 case 15's to measure.
        var styles = XDocument.Load(SourcePath("src", "Noto.UI", "Styles", "Settings.xaml")).Descendants()
            .Where(e => e.Name.LocalName == "Style" && e.Attribute(X + "Key") is not null)
            .ToDictionary(e => (string)e.Attribute(X + "Key")!);
        string Setter(string style, string property) =>
            (string)styles[style].Elements().Single(s => (string?)s.Attribute("Property") == property).Attribute("Value")!;
        XElement scroll = Named(PageXaml, "SettingsScroll");

        Assert.Equal("{StaticResource ScrollInset}", (string?)scroll.Attribute("Padding"));
        Assert.Equal("{StaticResource ScrollBleed}", (string?)scroll.Attribute("Margin"));
        Assert.DoesNotContain("ScrollBarGutter", File.ReadAllText(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")), StringComparison.Ordinal);
        Assert.Equal("{StaticResource SettingChoiceMinWidth}", Setter("SettingComboBoxStyle", "MinWidth"));

        foreach (string style in new[] { "SettingComboBoxStyle", "SettingButtonStyle", "SettingSubtleButtonStyle", "SettingDestructiveButtonStyle" })
        {
            Assert.Equal("{StaticResource RadiusMedium}", Setter(style, "CornerRadius"));
        }

        var unrounded = scroll.Descendants()
            .Where(e => e.Name.LocalName is "Button" or "ComboBox")
            .Select(e => (string?)e.Attribute("Style"))
            .Where(s => s is not ("{StaticResource SettingButtonStyle}" or "{StaticResource SettingSubtleButtonStyle}" or "{StaticResource SettingDestructiveButtonStyle}" or "{StaticResource SettingComboBoxStyle}"))
            .ToList();
        Assert.True(unrounded.Count == 0, "A control in a settings group without a settings style: " + string.Join(", ", unrounded));

        // The shared button template draws the radius it is given, so the style's setter is what the user sees.
        XDocument buttons = XDocument.Load(SourcePath("src", "Noto.UI", "Styles", "Buttons.xaml"));
        XElement template = buttons.Descendants().Single(e => (string?)e.Attribute(X + "Key") == "ButtonTemplate");
        var radii = template.Descendants().Select(e => (string?)e.Attribute("CornerRadius")).Where(r => r is not null).ToList();
        Assert.Equal(3, radii.Count);
        Assert.All(radii, r => Assert.Equal("{TemplateBinding CornerRadius}", r));
    }

    [Fact]
    public void The_page_itself_is_the_settings_root_ui_automation_can_see()
    {
        // Measured on the frozen Release build: SettingsRoot on the page's inner grid never reached UI Automation; a
        // panel has no automation peer, and neither has a UserControl. The page carries the id and the name and creates
        // its own peer, so the id names an element that exists. What UI Automation then shows, through each entry and
        // after each close, is Invoke-Settings.ps1 case 1's to prove.
        XElement root = PageXaml.Root!;

        Assert.Equal("SettingsRoot", (string?)root.Attribute("AutomationProperties.AutomationId"));
        Assert.Equal("Settings", (string?)root.Attribute("AutomationProperties.Name"));
        Assert.Matches(@"override [\w.]*AutomationPeer OnCreateAutomationPeer\(\) =>\s*new [\w.]*AutomationPeer\(this\);", Page);

        // No id anywhere in the window is set where UI Automation cannot see it.
        string[] peerless = ["Grid", "StackPanel", "Canvas", "RelativePanel", "VariableSizedWrapGrid", "Border", "Viewbox"];
        var hidden = Directory.EnumerateFiles(Windows, "*.xaml")
            .SelectMany(f => XDocument.Load(f).Descendants())
            .Where(e => e.Attribute("AutomationProperties.AutomationId") is not null && peerless.Contains(e.Name.LocalName))
            .Select(e => $"{e.Name.LocalName} {(string?)e.Attribute("AutomationProperties.AutomationId")}")
            .ToList();
        Assert.True(hidden.Count == 0, "AutomationId on an element with no automation peer: " + string.Join(", ", hidden));
    }

    [Fact]
    public void Nothing_beyond_the_approved_scope_is_built()
    {
        // No navigation view (the page list is a ListView), no window but the drawer and Settings, no new activation surface.
        string views = string.Join('\n', Directory.EnumerateFiles(Windows, "*.xaml").Select(File.ReadAllText));
        string code = string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code));

        Assert.DoesNotContain("NavigationView", views, StringComparison.Ordinal);
        Assert.Equal(["MainWindow", "SettingsWindow"], Regex.Matches(code, @"partial class (\w+) : Window\b").Select(m => m.Groups[1].Value).Order());
        Assert.DoesNotContain("Storyboard", views, StringComparison.Ordinal);

        // Motion (Slice 1.3) runs on the compositor in two places, the drawer's and the cards' (#337), never through storyboards or anywhere else; the floating
        // drawer's shadow (D10) and the scroll bars' fade with the window's activation (#335) are the others, each in its own file.
        var composing = Directory.EnumerateFiles(Windows, "*.cs").Where(f => Code(f).Contains("ElementCompositionPreview", StringComparison.Ordinal)).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(["CardMotion.cs", "ContentMotion.cs", "DrawerShadow.cs", "ScrollBars.cs"], composing);
    }

    [Fact]
    public void The_page_list_has_seven_pages_each_one_panel_and_only_the_first_is_shown()
    {
        // D1 (#386): General, Sidebar, Appearance, Editor, Shortcuts, Data and About; no Licence. A real selection, the
        // list-row style's states (so hover, pressed, selected and the focus ring are the design system's), and a page
        // changed by the list alone.
        XElement nav = Named(PageXaml, "SettingsNav");
        string[] pages = ["General", "Sidebar", "Appearance", "Editor", "Shortcuts", "Data", "About"];

        Assert.Equal("ListView", nav.Name.LocalName);
        Assert.Equal("Single", (string?)nav.Attribute("SelectionMode"));
        Assert.Equal("OnPageSelected", (string?)nav.Attribute("SelectionChanged"));
        Assert.Equal("Settings pages", (string?)nav.Attribute("AutomationProperties.Name"));
        Assert.Equal(pages, nav.Elements().Select(i => (string?)i.Attribute("Tag")));
        Assert.Equal(pages, nav.Elements().Select(i => (string?)i.Attribute("Content")));
        Assert.All(nav.Elements(), i =>
        {
            Assert.Equal("{StaticResource SettingsNavRowStyle}", (string?)i.Attribute("Style"));
            Assert.Equal((string?)i.Attribute("Content"), (string?)i.Attribute("AutomationProperties.Name"));
        });

        // Each page is a panel under the one scroll viewer, named for its item's tag; the first is visible, the rest collapsed.
        XElement scroll = Named(PageXaml, "SettingsScroll");
        XElement host = Assert.Single(scroll.Elements());
        Assert.Equal(pages.Select(p => p + "Page"), host.Elements().Select(e => (string?)e.Attribute(X + "Name")));
        Assert.Equal(["General"], host.Elements().Where(e => (string?)e.Attribute("Visibility") != "Collapsed").Select(e => ((string)e.Attribute(X + "Name")!)[..^4]));

        // One level-2 title each, and none of them are outside a page.
        foreach (XElement panel in host.Elements())
        {
            Assert.Single(panel.Descendants(), e => (string?)e.Attribute("AutomationProperties.HeadingLevel") == "Level2");
        }

        Assert.Equal(7, PageXaml.Descendants().Count(e => (string?)e.Attribute("AutomationProperties.HeadingLevel") == "Level2"));

        // Selecting shows the one panel and hides the rest; the list's entry takes the keyboard when the window opens, and a
        // page chosen by the pointer takes focus to its first control (by the arrow keys it stays, so the next arrow works).
        Assert.Contains("private FrameworkElement[] Pages => [GeneralPage, SidebarPage, AppearancePage, EditorPage, ShortcutsPage, DataPage, AboutPage];", Page, StringComparison.Ordinal);
        Assert.Contains("panel.Visibility = panel.Name == shown ? Visibility.Visible : Visibility.Collapsed;", Body(Page, "OnPageSelected"), StringComparison.Ordinal);
        Assert.Equal("OnNavTapped", (string?)nav.Attribute("Tapped"));
        Assert.Contains("FocusManager.FindFirstFocusableElement(Pages.First(p => p.Visibility == Visibility.Visible))", Body(Page, "FocusPage"), StringComparison.Ordinal);
        Assert.Matches(@"InitializeComponent\(\);\s*ShowAbout\(\);\s*SettingsNav\.SelectedIndex = 0;", Page);
    }

    [Fact]
    public void Every_setting_control_is_on_exactly_one_page_and_a_new_one_must_be_placed()
    {
        // The regrouping (#386, D1): every named switch, choice and button is under one page's panel, and each is on the
        // page the plan puts it on. A control that is in no table row fails here until it is given a page.
        var pageOf = new Dictionary<string, string[]>
        {
            ["General"] = ["LaunchAtLoginSetting", "OpenStartupAppsButton", "HideOnDeactivationSetting", "SingleClickSetting", "OpenLastFolderSetting", "NewNotePlacementSetting", "NewNoteModeSetting", "AskFolderSetting"],
            ["Sidebar"] = ["SideSetting", "EscapeSetting", "HotSideSetting", "DragRevealSetting", "OpenBarSetting", "OpenBarDropSetting", "NotificationIconSetting"],
            ["Appearance"] = ["ThemeSetting", "InstallThemeButton", "RevealThemeButton", "RemoveThemeButton", "ThemeFileSetting", "NoteColorStyleSetting", "NewNoteColorSetting", "ColorChipsSetting", "NoteFontSetting", "NoteSizeSetting", "LineHeightSetting", "ParagraphSpacingSetting"],
            ["Editor"] = ["FormatToolbarSetting", "FileLinksSetting", "ColorCopyFormatSetting", "PasteCodeBlockSetting", "CheckedTasksToBottomSetting", "PictureDropSetting", "TextFileDropSetting", "RecycleImportedFilesSetting"],
            ["Shortcuts"] = ["HotkeyEnabledSetting", "HotkeyRecorder", "NewNoteHotkeySetting", "NewNoteHotkeyRecorder", "ClipboardNoteHotkeySetting", "ClipboardNoteHotkeyRecorder", "SearchHotkeySetting", "SearchHotkeyRecorder", "ChangeSideHotkeySetting", "ChangeSideHotkeyRecorder", "KeepOpenHotkeySetting", "KeepOpenHotkeyRecorder", "CtrlEnterHidesSetting"],
            ["Data"] = ["RevealDataFolderButton", "BackupButton", "AutomaticBackupSetting", "BackupFrequencySetting", "DefaultBackupFolderButton", "BackupFolderButton", "RestoreButton", "ExportButton", "ImportButton", "DataCancelButton", "PictureBackgroundSetting", "PictureMarginsSetting", "PictureShapeSetting", "PictureFooterSetting"],
            ["About"] = ["ShowWelcomeButton", "CopyVersionButton", "OpenLogsButton"],
        };

        XElement host = Named(PageXaml, "SettingsScroll").Elements().Single();
        var controls = host.Descendants()
            .Where(e => e.Name.LocalName is "ToggleSwitch" or "ComboBox" or "Button" && e.Attribute(X + "Name") is not null)
            .Select(e => (string)e.Attribute(X + "Name")!)
            .ToList();

        Assert.Equal(pageOf.Values.SelectMany(v => v).Order(), controls.Order());

        foreach ((string page, string[] names) in pageOf)
        {
            XElement panel = Named(PageXaml, page + "Page");

            foreach (XElement control in names.Select(name => Named(PageXaml, name)))
            {
                Assert.Equal(1, control.Ancestors().Count(a => host.Elements().Contains(a)));
                Assert.Same(panel, control.Ancestors().Single(a => host.Elements().Contains(a)));
            }
        }
    }

    [Fact]
    public void The_pages_styles_are_the_design_systems_and_hold_no_literal()
    {
        // ADR-011 rule 1 (#386): the list is the list-row template under a token width, and the titles are the surface
        // title style. The only new token is the list's width.
        Assert.Equal("{StaticResource SettingsNavWidth}", (string?)PageXaml.Descendants().First(e => e.Name.LocalName == "ColumnDefinition").Attribute("Width"));
        // A Grid column width is a GridLength: an x:Double here fails to load SettingsWindow at run time (found by running it).
        Assert.Contains(XDocument.Load(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")).Descendants(), e => e.Name.LocalName == "GridLength" && (string?)e.Attribute(X + "Key") == "SettingsNavWidth");

        foreach (string title in new[] { "General", "Sidebar", "Appearance", "Editor", "Shortcuts", "Data", "About" })
        {
            XElement heading = PageXaml.Descendants().Single(e => (string?)e.Attribute("Text") == title && (string?)e.Attribute("AutomationProperties.HeadingLevel") == "Level2");
            Assert.Equal("{StaticResource SettingsPageTitleStyle}", (string?)heading.Attribute("Style"));
        }
    }

    // ---------------------------------------------------------------- helpers

    private static XElement Named(XDocument document, string name) =>
        document.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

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
