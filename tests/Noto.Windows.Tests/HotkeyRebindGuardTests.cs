using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.Core.Activation;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Slice 1.2b in the source: the hotkey keeps one owner, Settings reaches it only through delegates, the recorder
/// suspends the chord only while it listens and gives it back on every way out, and the rebind runs the tested
/// procedure with the owner's own effects. What the running application does is the settings harness's to prove.
/// </summary>
public sealed class HotkeyRebindGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string App = Code(Path.Join(Windows, "App.xaml.cs"));
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
    private static readonly string Page = Code(Path.Join(Windows, "SettingsPage.xaml.cs"));
    private static readonly string SettingsWindowCode = Code(Path.Join(Windows, "SettingsWindow.xaml.cs"));
    private static readonly XDocument PageXaml = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));

    // ---------------------------------------------------------------- one owner

    [Fact]
    public void The_hotkey_has_one_owner_and_settings_never_touches_windows_directly()
    {
        // Every registration is made in one place in the composition root; the settings page and the window make none.
        string allWindows = string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code));
        Assert.Equal(1, Regex.Count(allWindows, @"GlobalHotkey\.Create\(\)"));
        Assert.Contains("GlobalHotkey.Create()", Body(App, "RegisterHotkey"), StringComparison.Ordinal);

        string[] forbidden = ["GlobalHotkey", "RegisterHotKey", "UnregisterHotKey", "NativeMethods", "DllImport", "Registry", "LoginRegistration", "DockedWindow", "TrayIcon"];
        var direct = forbidden.Where(f => Page.Contains(f, StringComparison.Ordinal)).ToList();
        Assert.True(direct.Count == 0, "The settings page reaches past its owners: " + string.Join(", ", direct));

        // Start-up and rebind share the one registration path, for every global action (F17).
        Assert.Contains("RegisterHotkey(chord, action)", Body(App, "StartHotkey"), StringComparison.Ordinal);
        Assert.Contains("hotkey.Pressed += (_, e) => OnHotkeyPressed(action, e.MessageTime);", Body(App, "RegisterHotkey"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_rebind_runs_the_tested_procedure_with_the_owners_own_effects()
    {
        string rebind = Body(App, "RebindHotkey");

        Assert.Matches(@"HotkeyRebinding\.Rebind\(\s*candidate,\s*current,\s*HotkeyOf\(action\),\s*chord => RegisterHotkey\(chord, action\),\s*static old => old\.Dispose\(\),\s*chord => preferences\.SetHotkeyBindingFor\(action, chord\)\);", rebind);
        Assert.Contains("SetHotkeyOf(action, result.Active);", rebind, StringComparison.Ordinal);

        // Off, the keys change all the same, by the procedure that leaves nothing registered.
        Assert.Matches(@"if \(!preferences\.HotkeyEnabledFor\(action\)\)\s*\{[^}]*HotkeyRebinding\.ChangeWhileOff\(\s*candidate,\s*current,\s*chord => RegisterHotkey\(chord, action\),\s*static probe => probe\.Dispose\(\),\s*chord => preferences\.SetHotkeyBindingFor\(action, chord\)\);", rebind);
        Assert.DoesNotContain("HotkeyEnabledFor", Body(Page, "OnRecorderClick"), StringComparison.Ordinal);
        Assert.Contains("if (HotkeyChord.TryParse(preferences.HotkeyBindingFor(other), out HotkeyChord taken) && candidate == taken)", rebind, StringComparison.Ordinal);

        // Another of Noto's own chords is refused by name before Windows is asked (F17).
        Assert.True(rebind.IndexOf("is already Noto's shortcut to", StringComparison.Ordinal) < rebind.IndexOf("HotkeyRebinding.Rebind(", StringComparison.Ordinal));

        // A refused chord leaves no registration behind: the instance is disposed before returning.
        string register = Body(App, "RegisterHotkey");
        Assert.Matches(@"if \(!registration\.IsRegistered\)\s*\{[\s\S]*?return \(registration, null\);", register);
        Assert.Contains("hotkey?.Dispose();", register, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- suspension

    [Fact]
    public void A_press_is_ignored_only_while_recording_and_only_while_noto_is_in_front()
    {
        string pressed = Body(App, "OnHotkeyPressed");

        // A press made while recording counts as recording, even when it arrives once recording has ended (F17).
        Assert.Matches(@"if \(\(_hotkeySuspended \|\| messageTime - _hotkeyResumedAt <= 0\) && NotoInFront\(\)\)\s*\{[^}]*return;", pressed);

        // "In front" is the drawer or the Settings window (#386): the recorder lives in the latter, and the F17 press that
        // reaches the show/hide hotkey after recording would otherwise hide the drawer behind it.
        Assert.Contains("_windowHandle is not null && WorkspaceToggle.NotoInFront(WindowActivation.PresenceOf(_windowHandle), SettingsInFront());", App, StringComparison.Ordinal);
        Assert.True(pressed.IndexOf("_hotkeySuspended", StringComparison.Ordinal) < pressed.IndexOf("OnActivationRequested", StringComparison.Ordinal));
    }

    [Fact]
    public void Recording_suspends_the_chord_and_every_way_out_gives_it_back()
    {
        Assert.Matches(@"_recording = true;\s*_context\.SuspendHotkey\(true\);", Body(Page, "OnRecorderClick"));

        // The one way out, and the chord given back in a finally, so even a failing rebind restores it.
        Assert.Matches(@"_recording = false;\s*try\s*\{[\s\S]*\}\s*finally\s*\{[\s\S]*finally\s*\{\s*_context\?\.SuspendHotkey\(false\);", Body(Page, "EndRecording"));

        string keys = Body(Page, "OnRecorderKeyDown");
        Assert.Contains("e.Handled = true;", keys, StringComparison.Ordinal);

        // Every key that reaches the page is read here, as it always was.
        Assert.Matches(@"e\.Handled = true;\s*Record\(\(int\)e\.Key, Held\(\)\);\s*\}$", keys);

        string record = Body(Page, "Record");
        Assert.Matches(@"key == \(int\)global::Windows\.System\.VirtualKey\.Escape && held == HotkeyModifiers\.None\)\s*\{\s*EndRecording\(", record);

        // A chord is tried, and recording ends whatever happens: refused, announced, or thrown.
        Assert.Matches(@"case RecordedKind\.Chord:[\s\S]*?try\s*\{\s*\(HotkeyRebindOutcome _, message\) = _context\.RebindHotkey\(_recordingAction, chord\);\s*\}\s*finally\s*\{\s*EndRecording\(message\);\s*\}", record);

        Assert.Contains("private void OnRecorderLostFocus(object sender, RoutedEventArgs e) => CancelRecording();", Page, StringComparison.Ordinal);
        Assert.Matches(@"if \(_recording\)\s*\{\s*EndRecording\(", Body(Page, "CancelRecording"));
        Assert.Matches(@"if \(_recording\)\s*\{\s*args\.Handled = true;", Body(Page, "OnRecorderAccelerators"));

        // Losing activation and closing Settings cancel too.
        Assert.Matches(@"if \(!active\)\s*\{\s*SettingsContent\.CancelRecording\(\);", Body(SettingsWindowCode, "OnActivated"));
        Assert.Contains("SettingsContent.CancelRecording();", Body(SettingsWindowCode, "OnClosing"), StringComparison.Ordinal);
        Assert.DoesNotContain("CancelRecording", Main, StringComparison.Ordinal);
    }

    [Fact]
    public void A_held_chord_is_observed_below_every_applications_shortcuts_for_one_recording_only()
    {
        // Measured: a chord another application holds is delivered to it, never to this page. While the recorder listens,
        // the keys are observed below the applications' shortcuts and read once, on the UI thread.
        Assert.Matches(
            @"_recording = true;\s*_context\.SuspendHotkey\(true\);[\s\S]*_recorderKeys = _context\.ObserveRecorderKeys\(action, \(key, held\) => _ = DispatcherQueue\.TryEnqueueGuarded\(\(\) => Record\(key, held\)\)\);\s*\}$",
            Body(Page, "OnRecorderClick"));

        // Ended with the recording, on every route (Escape, a chord, focus lost, deactivation, Settings closed all reach
        // EndRecording), before the chord is given back, and even if ending throws.
        Assert.Matches(
            @"finally\s*\{\s*IDisposable\? keys = _recorderKeys;\s*_recorderKeys = null;\s*try\s*\{\s*keys\?\.Dispose\(\);\s*\}\s*finally\s*\{\s*_context\?\.SuspendHotkey\(false\);",
            Body(Page, "EndRecording"));
        Assert.Equal(2, Regex.Count(Page, @"_recorderKeys = "));

        // One place starts it: the composition root, for the settings context, with the Settings window as its owner (#386).
        string allWindows = string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code));
        Assert.Equal(1, Regex.Count(allWindows, @"RecorderKeyboard\.Start\("));
        Assert.Contains("(action, pressed) => ObserveRecorderKeys(action, pressed, preferences)", App, StringComparison.Ordinal);

        // Only a chord the window will never receive is passed on: one that cannot be registered now. Every other key
        // reaches the page and is read there once; Noto's own registered chord stays the hotkey's, ignored while
        // recording, as the rebind's "same chord, registered" rule has it.
        string observe = Body(App, "ObserveRecorderKeys");
        Assert.Matches(@"return RecorderKeyboard\.Start\(settings\.Handle, \(key, held\) =>", observe);
        Assert.Matches(
            @"if \(HotkeyRecording\.Read\(key, held\) is not \(RecordedKind\.Chord, HotkeyChord chord\)\)\s*\{\s*return;\s*\}\s*bool own = HotkeyOf\(action\) is \{ IsRegistered: true \}\s*&& HotkeyChord\.TryParse\(preferences\.HotkeyBindingFor\(action\), out HotkeyChord current\)\s*&& chord == current;\s*if \(!own && !GlobalHotkey\.IsFree\(chord\)\)\s*\{\s*pressed\(key, held\);\s*\}",
            observe);
        Assert.Equal(1, Regex.Count(allWindows, @"GlobalHotkey\.IsFree\("));
    }

    [Fact]
    public void The_recorder_hook_swallows_no_failure_Noto_treats_as_fatal()
    {
        // Noto's rule for a catch-all: it never swallows running out of memory or stack. The hook's callback catches
        // so that nothing crosses the native boundary, and it keeps that rule; the next hook is still called after it.
        string hook = Code(SourcePath("src", "Noto.Platform.Windows", "RecorderKeyboard.cs"));
        string onKey = hook[hook.IndexOf("private static nint OnKey(", StringComparison.Ordinal)..];

        Assert.Single(Regex.Matches(onKey, @"catch \(Exception"));
        Assert.Matches(@"catch \(Exception ex\) when \(ex is not \(OutOfMemoryException or StackOverflowException\)\)", onKey);
        Assert.True(
            onKey.IndexOf("return NativeMethods.CallNextHookEx(0, code, message, data);", StringComparison.Ordinal)
                > onKey.IndexOf("catch (Exception", StringComparison.Ordinal),
            "The next hook must be called after the report, whether or not it failed.");
    }

    [Fact]
    public void Every_catch_all_in_the_platform_layer_is_filtered()
    {
        // Every `catch (Exception` in Noto.Platform.Windows names what it handles, or excludes what it must not
        // (OutOfMemoryException, StackOverflowException): none is a bare catch-all.
        string platform = Path.GetDirectoryName(SourcePath("src", "Noto.Platform.Windows", "RecorderKeyboard.cs"))!;
        var bare = Directory.EnumerateFiles(platform, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => Regex.Matches(Code(f), @"catch \(Exception(?: \w+)?\)(?!\s*when)").Select(_ => Path.GetFileName(f)))
            .ToList();

        Assert.True(bare.Count == 0, "Bare catch-alls in: " + string.Join(", ", bare));
    }

    [Fact]
    public void A_successful_rebind_shows_the_new_chord_at_once()
    {
        // The recorder reads back what is stored, which after a rebind is the chord now registered.
        Assert.Contains("ShowShortcut(_context.Preferences);", Body(Page, "EndRecording"), StringComparison.Ordinal);

        // On or off, a recorder can be used, and its keys say which it is.
        string show = Body(Page, "ShowShortcut");
        Assert.DoesNotContain("IsEnabled", show, StringComparison.Ordinal);
        Assert.Contains("ShowKeys(action, shown, preferences.HotkeyEnabledFor(action) ? KeyCapLook.Active : KeyCapLook.Idle);", show, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_global_shortcut_is_one_row_its_keys_then_its_switch_and_its_messages_under_both()
    {
        var rows = Group("From any app").Descendants(Ui + "SettingRow").ToList();
        Assert.Equal(Enum.GetValues<Noto.Core.Activation.GlobalAction>().Length, rows.Count);

        foreach (XElement row in rows)
        {
            Assert.Equal("Button", row.Element(Ui + "SettingRow.Beside")!.Elements().Single().Name.LocalName);
            Assert.Equal("ToggleSwitch", row.Elements().Last().Name.LocalName);
            Assert.Equal("True", (string?)row.Attribute("KeepsSide"));
            Assert.Equal(2, row.Element(Ui + "SettingRow.Notes")!.Descendants().Count(e => (string?)e.Attribute("AutomationProperties.LiveSetting") == "Assertive"));
        }

        Assert.DoesNotContain("ChordText", PageXaml.ToString(), StringComparison.Ordinal); // the keys are said once
    }

    [Fact]
    public void The_keys_listed_for_inside_noto_are_ones_it_answers_and_none_is_a_button()
    {
        var keys = Group("Inside Noto").Descendants(Ui + "KeyCaps").ToList();
        Assert.Equal(["Ctrl+N", "Ctrl+F", "Ctrl+,", "Ctrl+D", "Ctrl+W"], keys.Select(k => (string?)k.Attribute("Keys")));
        Assert.All(keys, k => Assert.Equal("Fixed", (string?)k.Attribute("Look")));

        // Ctrl+, is no chord a global shortcut could take, so it is on no list; the window makes it (OnSettingsAccelerator).
        foreach (XElement key in keys.Where(k => (string?)k.Attribute("Keys") != "Ctrl+,"))
        {
            Assert.NotNull(InAppChords.CommandFor(HotkeyChord.Parse((string)key.Attribute("Keys")!)));
        }

        Assert.Contains("Key = (VirtualKey)0xBC, Modifiers = VirtualKeyModifiers.Control", Main, StringComparison.Ordinal);
        Assert.DoesNotContain(Group("Inside Noto").Descendants(), e => e.Name.LocalName == "Button");
    }

    private static readonly XNamespace Ui = "using:Noto.UI.Controls";

    private static XElement Group(string caption) => PageXaml.Descendants(Ui + "SettingsGroup").Single(g => (string?)g.Attribute("Caption") == caption);

    [Fact]
    public void A_shortcuts_keys_are_read_as_one_text()
    {
        string caps = Code(SourcePath("src", "Noto.UI", "Controls", "KeyCaps.cs"));
        Assert.Contains("GetNameCore() => ((KeyCaps)Owner).Keys;", caps, StringComparison.Ordinal);
        Assert.Contains("GetChildrenCore() => [];", caps, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- accessibility

    [Fact]
    public void The_recorder_has_a_name_instructions_and_an_announced_status()
    {
        XElement recorder = Named("HotkeyRecorder");
        XElement status = Named("HotkeyRecorderStatus");

        Assert.False(string.IsNullOrWhiteSpace((string?)recorder.Attribute("AutomationProperties.Name")));
        Assert.Contains("Escape cancels", (string?)recorder.Attribute("AutomationProperties.HelpText") ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("Assertive", (string?)status.Attribute("AutomationProperties.LiveSetting"));
        Assert.Null(status.Attribute("AutomationProperties.Name"));

        // The current chord is part of the recorder's name, kept current.
        Assert.Contains("AutomationProperties.SetName(RecorderOf(action), $\"{name} shortcut, {shown}. Select to change it.\");", Page, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- window chords (#272)

    [Fact]
    public void The_rebind_refuses_a_chord_noto_uses_in_its_own_window_by_name_and_keeps_the_old_one()
    {
        string rebind = Body(App, "RebindHotkey");

        Assert.Contains("InAppChords.CommandFor(candidate) is { } command", rebind, StringComparison.Ordinal);
        Assert.Contains("is Noto's {command} shortcut. The shortcut is still {HotkeyRebinding.Show(current)}.", rebind, StringComparison.Ordinal);

        // Refused before Windows is asked, so nothing is registered, released or stored.
        int refused = rebind.IndexOf("InAppChords.CommandFor(candidate)", StringComparison.Ordinal);
        Assert.True(refused < rebind.IndexOf("HotkeyRebinding.Rebind(", StringComparison.Ordinal));

        // It reuses the refusal trace the settings harness reads.
        Assert.Matches(@"CommandFor\(candidate\) is \{ \} command\)\s*\{\s*Trace\.WriteLine\(\$""Noto\.Hotkey rebind outcome=Refused refusal=Noto ", rebind);
    }

    [Fact]
    public void Every_chord_the_editor_and_the_window_bind_is_on_the_refusal_list()
    {
        // The editor's table: (VirtualKey.B, false) is Ctrl+B, (VirtualKey.P, true) is Ctrl+Shift+P. A letter missing from
        // the list is a chord a global shortcut could take, so a new editor chord fails here until it is listed.
        string editor = Body(Code(Path.Join(Windows, "NoteEditorHost.xaml.cs")), "Chord");
        var chords = Regex.Matches(editor, @"\(VirtualKey\.(?<key>[A-Z0-9]),\s*(?<shift>true|false)\)")
            .Select(m => "Ctrl+" + (m.Groups["shift"].Value == "true" ? "Shift+" : string.Empty) + m.Groups["key"].Value)
            .ToList();
        Assert.True(chords.Count >= 15, "The editor's chord table was not read.");

        // The window's accelerators in MainWindow.xaml: Key="N" Modifiers="Control,Shift" (Menu is the Alt key).
        string xaml = File.ReadAllText(Path.Join(Windows, "MainWindow.xaml"));
        var accelerators = Regex.Matches(xaml, @"<KeyboardAccelerator Key=""(?<key>[A-Z0-9])"" Modifiers=""(?<mods>[A-Za-z,]+)""")
            .Select(m => m.Groups["mods"].Value.Replace("Control", "Ctrl", StringComparison.Ordinal).Replace("Menu", "Alt", StringComparison.Ordinal).Replace(',', '+') + "+" + m.Groups["key"].Value);
        Assert.NotEmpty(accelerators);

        var missing = chords
            .Concat(accelerators)
            .Where(c => InAppChords.CommandFor(HotkeyChord.Parse(c)) is null)
            .ToList();
        Assert.True(missing.Count == 0, "Not on the InAppChords refusal list: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_letter_or_digit_key_a_page_or_the_window_handles_in_code_is_on_the_refusal_list()
    {
        // The scan above reads the editor's table and MainWindow.xaml only. Pages and the window also answer keys in code
        // (SearchResultsView's Ctrl+R, MainWindow's Ctrl+F and colour chords), and a chord missing here is registered system-wide,
        // so Windows would consume it before the page saw it (#272). Every VirtualKey.<letter or digit> a Windows source
        // file names, other than the editor's Chord table (read above), must have its Ctrl+ chord on the list: every
        // handler names the key beside a Control check. The Shift form cannot be derived from source text, so the next
        // test lists Search's by hand.
        string editorFile = Path.Join(Windows, "NoteEditorHost.xaml.cs");
        var found = new List<string>();

        foreach (string file in Directory.EnumerateFiles(Windows, "*.cs"))
        {
            string code = Code(file);

            if (file == editorFile)
            {
                code = code.Replace(Body(code, "Chord"), string.Empty, StringComparison.Ordinal);
            }

            found.AddRange(Regex.Matches(code, @"VirtualKey\.(?:(?<key>[A-Z])|Number(?<key>[0-9]))\b")
                .Select(m => "Ctrl+" + m.Groups["key"].Value)
                .Where(chord => InAppChords.CommandFor(HotkeyChord.Parse(chord)) is null)
                .Select(chord => $"{chord} ({Path.GetFileName(file)})"));
        }

        Assert.True(found.Count == 0, "Handled in code but not on the InAppChords refusal list: " + string.Join(", ", found.Distinct()));
        Assert.Contains("VirtualKey.R", Code(Path.Join(Windows, "SearchResultsView.xaml.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_chord_a_page_handles_with_shift_is_on_the_refusal_list()
    {
        // Hand-listed, because whether a page's handler also answers Shift is a branch (IsDown(VirtualKey.Shift)) that
        // source text cannot report as a chord. Search's, from SearchResultsView.OnBoxPreviewKeyDown and OnListPreviewKeyDown:
        // Ctrl+C and Ctrl+Shift+C copy, Ctrl+R opens the first link. The Recycle Bin, Welcome and Settings answer no
        // letter chord (the scan above would list one); Settings' recorder takes every key as its own.
        string search = Code(Path.Join(Windows, "SearchResultsView.xaml.cs"));
        Assert.Contains("IsDown(VirtualKey.Shift) ? SearchText.WithoutTitle(note.Content)", search, StringComparison.Ordinal);

        string[] chords = ["Ctrl+C", "Ctrl+Shift+C", "Ctrl+R"];
        var missing = chords.Where(c => InAppChords.CommandFor(HotkeyChord.Parse(c)) is null).ToList();
        Assert.True(missing.Count == 0, "Not on the InAppChords refusal list: " + string.Join(", ", missing));
    }

    // ---------------------------------------------------------------- helpers

    private static XElement Named(string name) => PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"(private|internal|public)( static)? [\w?<>,()\s]+ {method}\(");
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
