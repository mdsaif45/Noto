using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Noto.Core;
using Noto.Core.Activation;
using Noto.Core.Automation;
using Noto.Core.Commands;
using Noto.Core.Diagnostics;
using Noto.Core.Folders;
using Noto.Core.Notes;
using Noto.Core.Portability;
using Noto.Core.Settings;
using Noto.Core.Storage;
using Noto.Core.Workspace;
using Noto.Infrastructure.Diagnostics;
using Noto.Infrastructure.Portability;
using Noto.Infrastructure.Storage;
using Noto.Platform.Windows;
using Noto.UseCases.Commands;
using Noto.UseCases.Folders;
using Noto.UseCases.Lifetime;
using Noto.UseCases.Notes;
using Noto.UseCases.Workspace;
using Velopack;
using Windows.Graphics;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace Noto;

/// <summary>
/// Application entry point and composition root.
/// </summary>
/// <remarks>
/// <para>
/// <b>This is the only place in the application that names a concrete
/// Infrastructure type.</b> Views receive use cases and never see
/// <see cref="NotoDatabase"/>, a repository, or SQLite — which is what keeps
/// the dependency direction one-way (ADR-009) and makes the boundary
/// mechanically checkable rather than a convention.
/// </para>
/// <para>
/// Wiring is <b>manual</b>. The graph is six objects with no lifetime
/// complexity, and ADR-010 asks only that dispatch be "wired in the
/// composition root" — not that a container do it. A container earns its cost
/// when wiring becomes error-prone; this does not qualify yet.
/// </para>
/// <para>
/// <b>M2-0 integration spike.</b> The purpose is to prove one read and one
/// write reach real SQLite and come back. It was deliberately not a workspace:
/// no docking, no hotkey, no settings (#16, #9), and no design system (#22).
/// </para>
/// <para>
/// <b>#16 slices 2 and 3</b> add the first piece of the workspace: the window
/// docks to one vertical edge of the display it opened on — the edge and the
/// width both remembered — and the user can resize it from its inner edge.
/// <b>#16 slice 4</b> adds the global activation hotkey; <b>slice 5</b>
/// makes it show and hide the window (<see cref="WindowCoordinator"/>). The
/// window is not yet always-on-top.
/// </para>
/// <para>
/// <b>A17</b> makes Noto one process per data root (ADR-013): the first
/// launch owns the root; a later one hands its request to the owner and
/// exits before it opens the database or creates a window.
/// </para>
/// <para>
/// <b>#16 slice 6</b> makes it a drawer: topmost while shown, put away by
/// <c>Ctrl+W</c>, by Escape at the top level, or by losing activation to
/// another application — unless pinned for the session.
/// </para>
/// <para>
/// <b>#16 slice 7</b> adds the notification-area icon and the session's end
/// (ADR-014). The icon is an input surface only: what it asks for goes to the
/// coordinator or to the one close path, like everything else.
/// </para>
/// <para>
/// <b>Run at login</b> (#94, ADR-015): with <c>--login</c> Noto starts hidden —
/// it takes the data root only if it is free, never hands off, and never
/// activates the window, so nothing is shown until the user asks.
/// </para>
/// </remarks>
public partial class App : Application
{
    private const string DataRootSwitch = "--data-root=";

    /// <summary>
    /// Registers the global activation hotkey (#16 slice 4), if it is enabled.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Run at launch, and again when Settings turns the hotkey on (Slice 1).
    /// The binding is valid by construction: its setting's validity
    /// rule is the <see cref="HotkeyChord"/> grammar, so a malformed stored
    /// value has already fallen back to the default.
    /// </para>
    /// <para>
    /// <b>A refused chord never stops startup.</b> Taken by another process,
    /// reserved by Windows, or refused for any other reason: Noto runs without
    /// the hotkey, no other chord is tried, the stored setting is left alone,
    /// and nothing is retried until the next launch or until Settings turns it
    /// off and on. The refusal is reported in Settings (Slice 1) as well as
    /// written as a diagnostic.
    /// </para>
    /// </remarks>
    /// <param name="settings">The store the hotkey settings are read from.</param>
    /// <param name="refusal">Why the chord was not registered, for Settings; <see langword="null"/> when it was, or is off.</param>
    private GlobalHotkey? StartHotkey(SqliteSettingsStore settings, GlobalAction action, out string? refusal)
    {
        refusal = null;

        (SettingKey<bool> enabledKey, SettingKey<string> bindingKey) = action switch
        {
            GlobalAction.NewNote => (SettingKeys.NewNoteHotkeyEnabled, SettingKeys.NewNoteHotkeyBinding),
            GlobalAction.NoteFromClipboard => (SettingKeys.ClipboardNoteHotkeyEnabled, SettingKeys.ClipboardNoteHotkeyBinding),
            GlobalAction.Search => (SettingKeys.SearchHotkeyEnabled, SettingKeys.SearchHotkeyBinding),
            GlobalAction.ChangeSide => (SettingKeys.ChangeSideHotkeyEnabled, SettingKeys.ChangeSideHotkeyBinding),
            GlobalAction.KeepOpen => (SettingKeys.KeepOpenHotkeyEnabled, SettingKeys.KeepOpenHotkeyBinding),
            _ => (SettingKeys.HotkeyEnabled, SettingKeys.HotkeyBinding),
        };

        if (!settings.Read(enabledKey))
        {
            return null;
        }

        HotkeyChord chord = HotkeyChord.Parse(settings.Read(bindingKey));
        (HotkeyRegistration registration, GlobalHotkey? hotkey) = RegisterHotkey(chord, action);

        if (hotkey is null)
        {
            string shown = HotkeyRebinding.Show(chord);
            refusal = registration.Status == HotkeyRegistrationStatus.Conflict
                ? $"{shown} is in use by another app, so this shortcut is not working. Noto tries again each time it starts, or when you turn the shortcut off and on."
                : $"Windows did not accept {shown}, so this shortcut is not working.";
        }

        return hotkey;
    }

    /// <summary>
    /// Registers <paramref name="chord"/> on a new <see cref="GlobalHotkey"/>, wired to <paramref name="action"/>: the one
    /// place a hotkey registration is made, for every action, at start-up and when Settings rebinds (one instance holds
    /// one chord, so a rebind holds the old one on its instance until the new one is registered on another).
    /// </summary>
    /// <returns>The registration, and its owner when it was registered; <see langword="null"/> when refused, with nothing left behind.</returns>
    private (HotkeyRegistration Registration, GlobalHotkey? Hotkey) RegisterHotkey(HotkeyChord chord, GlobalAction action)
    {
        GlobalHotkey? hotkey = null;

        try
        {
            hotkey = GlobalHotkey.Create();
            HotkeyRegistration registration = hotkey.Register(chord);

            if (!registration.IsRegistered)
            {
                Debug.WriteLine($"The global hotkey {chord} was not registered: {registration.Status} ({registration.ErrorCode})");
                return (registration, null);
            }

            hotkey.Pressed += (_, e) => OnHotkeyPressed(action, e.MessageTime);

            // #11: the moment the hotkey is registered, for the performance baseline (Invoke-Performance.ps1).
            Trace.WriteLine($"Noto.Hotkey registered chord={chord} action={action}");

            // Ownership passes to the caller; the finally below must not dispose it.
            GlobalHotkey registered = hotkey;
            hotkey = null;
            return (registration, registered);
        }
        catch (Win32Exception ex)
        {
            Debug.WriteLine($"The global hotkey could not be set up: {ex.NativeErrorCode}");
            return (new HotkeyRegistration(HotkeyRegistrationStatus.Failed, ex.NativeErrorCode), null);
        }
        finally
        {
            hotkey?.Dispose();
        }
    }

    /// <summary>
    /// Settings' shortcut recorder is listening (Slice 1): a press of the show/hide chord while Noto is in front is
    /// ignored, so it cannot hide the Settings the user is recording in. The registration itself is kept throughout,
    /// so no other process can take the chord meanwhile.
    /// </summary>
    private bool _hotkeySuspended;

    /// <summary>
    /// When the recorder last gave the chords back (<see cref="Environment.TickCount"/>, as a message's time is). A chord
    /// pressed while it listened can arrive after it ended: recording the show/hide chord as the new-note shortcut is
    /// refused at once, and its own press then reached the show/hide hotkey and hid Settings (measured, F17).
    /// </summary>
    private int _hotkeyResumedAt = Environment.TickCount;

    /// <summary>Starts or ends the recorder's suspension of the hotkeys (Slice 1).</summary>
    private void SuspendHotkey(bool suspended)
    {
        _hotkeySuspended = suspended;
        if (!suspended)
        {
            _hotkeyResumedAt = Environment.TickCount;
        }

        Trace.WriteLine($"Noto.Hotkey suspended={suspended}");
    }

    /// <summary>
    /// The chords the recorder cannot receive, observed below every application's shortcuts for one recording
    /// (Slice 1.2b): a chord another application holds is delivered to it, never to Noto's window, so it is passed to
    /// the recorder from here, to be tried and refused like any other.
    /// </summary>
    /// <remarks>
    /// Only those: a chord that can be registered now reaches the window, and every key that is not a chord does too,
    /// so each is read once, by the page, as it always was. A press of the chord Noto holds stays the hotkey's, ignored
    /// while recording (the rebind's own "same chord, registered" rule, <see cref="HotkeyRebinding"/>).
    /// </remarks>
    /// <returns>The observation, to dispose when recording ends; <see langword="null"/> when there is none.</returns>
    private RecorderKeyboard? ObserveRecorderKeys(GlobalAction action, Action<int, HotkeyModifiers> pressed, WorkspacePreferences preferences)
    {
        // The recorder is the Settings window's (#386): it reports only while that window is in front.
        if (_settingsWindow is not { } settings)
        {
            return null;
        }

        return RecorderKeyboard.Start(settings.Handle, (key, held) =>
        {
            if (HotkeyRecording.Read(key, held) is not (RecordedKind.Chord, HotkeyChord chord))
            {
                return;
            }

            bool own = HotkeyOf(action) is { IsRegistered: true }
                && HotkeyChord.TryParse(preferences.HotkeyBindingFor(action), out HotkeyChord current)
                && chord == current;

            if (!own && !GlobalHotkey.IsFree(chord))
            {
                pressed(key, held);
            }
        });
    }

    /// <summary>
    /// Rebinds the show/hide hotkey from Settings' recorder (Slice 1): the new chord registered before the old one is
    /// released, then stored; refused, the old one stays registered and stored (<see cref="HotkeyRebinding"/>).
    /// </summary>
    /// <returns>How it ended, and what Settings announces.</returns>
    private (HotkeyRebindOutcome Outcome, string Message) RebindHotkey(GlobalAction action, HotkeyChord candidate, WorkspacePreferences preferences)
    {
        HotkeyChord current = HotkeyChord.Parse(preferences.HotkeyBindingFor(action));

        // A chord Noto answers inside its own window is refused by name too: registered system-wide it would take the
        // chord from the editor and every other app (#272).
        if (InAppChords.CommandFor(candidate) is { } command)
        {
            Trace.WriteLine($"Noto.Hotkey rebind outcome=Refused refusal=Noto from={current} to={candidate} action={action}");
            return (HotkeyRebindOutcome.Refused, $"{HotkeyRebinding.Show(candidate)} is Noto's {command} shortcut. The shortcut is still {HotkeyRebinding.Show(current)}.");
        }

        // Another of Noto's own shortcuts is refused by name: Windows would only say the chord is taken, and says nothing of one
        // that is turned off, which would then fail when it is turned on.
        foreach (GlobalAction other in Enum.GetValues<GlobalAction>().Where(a => a != action))
        {
            if (HotkeyChord.TryParse(preferences.HotkeyBindingFor(other), out HotkeyChord taken) && candidate == taken)
            {
                Trace.WriteLine($"Noto.Hotkey rebind outcome=Refused refusal=Noto from={current} to={candidate} action={action}");
                string what = other switch
                {
                    GlobalAction.NewNote => "make a new note",
                    GlobalAction.NoteFromClipboard => "make a note from the clipboard",
                    GlobalAction.Search => "search",
                    GlobalAction.ChangeSide => "change side",
                    GlobalAction.KeepOpen => "keep Noto open",
                    _ => "show and hide Noto",
                };
                return (HotkeyRebindOutcome.Refused, $"{HotkeyRebinding.Show(candidate)} is already Noto's shortcut to {what}. The shortcut is still {HotkeyRebinding.Show(current)}.");
            }
        }

        if (!preferences.HotkeyEnabledFor(action))
        {
            (HotkeyRebindOutcome changed, HotkeyRegistrationStatus refusal) = HotkeyRebinding.ChangeWhileOff(
                candidate,
                current,
                chord => RegisterHotkey(chord, action),
                static probe => probe.Dispose(),
                chord => preferences.SetHotkeyBindingFor(action, chord));

            Trace.WriteLine($"Noto.Hotkey rebind outcome={changed} refusal={refusal} from={current} to={candidate} registered=False action={action}");
            return (changed, HotkeyRebinding.Describe(changed, refusal, candidate, current));
        }

        HotkeyRebindResult<GlobalHotkey> result = HotkeyRebinding.Rebind(
            candidate,
            current,
            HotkeyOf(action),
            chord => RegisterHotkey(chord, action),
            static old => old.Dispose(),
            chord => preferences.SetHotkeyBindingFor(action, chord));

        SetHotkeyOf(action, result.Active);

        // A chord now registered clears "the shortcut is not working"; a refusal leaves whatever was true before.
        if (result.Active is not null)
        {
            ShowHotkeyMessage(action, null);
        }

        // The chords, never anything typed into a note: evidence for the settings harness.
        Trace.WriteLine($"Noto.Hotkey rebind outcome={result.Outcome} refusal={result.Refusal} from={current} to={candidate} registered={result.Active?.IsRegistered ?? false} action={action}");
        return (result.Outcome, HotkeyRebinding.Describe(result.Outcome, result.Refusal, candidate, current));
    }

    /// <summary>
    /// What the hotkey does (#16 slice 5): the show/hide toggle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Runs synchronously inside the hotkey's <c>WM_HOTKEY</c> handling,
    /// which is what entitles Noto to take the foreground from another
    /// application. The rules are <see cref="WorkspaceToggle"/>'s and are
    /// recorded in ADR-007 §4.
    /// </para>
    /// <para>
    /// If docking failed at launch there is no coordinator, and the hotkey
    /// falls back to slice 4's behaviour: bring the window forward, never hide.
    /// </para>
    /// </remarks>
    private void OnHotkeyPressed(GlobalAction action, int messageTime)
    {
        // Only while Noto is in front, the drawer or the Settings window: a hidden or background Noto is never left
        // without its shortcut, whatever state the recorder is in.
        if ((_hotkeySuspended || messageTime - _hotkeyResumedAt <= 0) && NotoInFront())
        {
            Trace.WriteLine("Noto.Hotkey pressed ignored=recording");
            return;
        }

        // The change-side and keep-open shortcuts (#198) change Noto where it is: never shown, never hidden. The side is
        // Settings › Side's own write, which the store announces and the dock applies at once (OnSettingChanged), so a
        // hidden Noto moves when it is next shown. Keep open is the header's toggle, the one pin path the tray and
        // Ctrl+D take; turned on while hidden, it is the tray's check that shows it.
        if (action == GlobalAction.ChangeSide)
        {
            if (_preferences is { } preferences)
            {
                bool kept = preferences.SetEdge(preferences.Edge == WorkspaceEdge.Left ? WorkspaceEdge.Right : WorkspaceEdge.Left);
                _settingsWindow?.Page.Refresh();
                Trace.WriteLine($"Noto.Hotkey pressed action={action} edge={preferences.Edge} kept={kept}");
            }

            return;
        }

        if (action == GlobalAction.KeepOpen)
        {
            if (_coordinator is not null)
            {
                _main?.SetPinned(!_coordinator.Pinned);
            }

            Trace.WriteLine($"Noto.Hotkey pressed action={action} pinned={_coordinator?.Pinned}");
            return;
        }

        // The new-note shortcuts (F17, F18) show Noto, never hide it, and have the window make a note ready to type in,
        // holding the clipboard for F18's; with Ask which folder on, once a folder is chosen (#243).
        // The search shortcut (F21) shows Noto, never hides it, with Search open.
        if (action == GlobalAction.Search)
        {
            if (ShowForShortcut(action, messageTime))
            {
                _main?.OpenSearchFromShortcut();
                Trace.WriteLine($"Noto.Hotkey pressed action={action}");
            }

            return;
        }

        if (action is GlobalAction.NewNote or GlobalAction.NoteFromClipboard)
        {
            if (ShowForShortcut(action, messageTime))
            {
                _main?.NewNoteFromGlobalShortcut(fromClipboard: action == GlobalAction.NoteFromClipboard);
                Trace.WriteLine($"Noto.Hotkey pressed action={action}");
            }

            return;
        }

        if (_coordinator is not null)
        {
            _ = _coordinator.OnActivationRequested(WorkspaceRequest.Toggle, messageTime);
        }
        else if (_windowHandle is not null)
        {
            _ = WindowActivation.BringToForeground(_windowHandle);
        }
    }

    /// <summary>
    /// Shows Noto, as a launch, for a shortcut that has work to do in it. <see langword="false"/> when the show was
    /// dropped over an exclusive full-screen application (ADR-007, #287): nothing happens then, so the work is skipped
    /// and no note is made out of sight.
    /// </summary>
    private bool ShowForShortcut(GlobalAction action, int messageTime)
    {
        if (_coordinator is not null)
        {
            if (_coordinator.OnActivationRequested(WorkspaceRequest.Launch, messageTime) != WorkspaceAction.Dropped)
            {
                return true;
            }

            Trace.WriteLine($"Noto.Hotkey pressed action={action} dropped=fullscreen");
            return false;
        }

        if (_windowHandle is not null)
        {
            _ = WindowActivation.BringToForeground(_windowHandle);
        }

        return true;
    }

    /// <summary>
    /// Whether Noto is in front: the drawer or the Settings window is the foreground window (#386, ADR-007). Read now,
    /// never remembered.
    /// </summary>
    private bool NotoInFront() =>
        _windowHandle is not null && WorkspaceToggle.NotoInFront(WindowActivation.PresenceOf(_windowHandle), SettingsInFront());

    /// <summary>Whether the Settings window is the foreground window; also the coordinator's "Noto is in front" input.</summary>
    private bool SettingsInFront() =>
        _settingsWindow is { } settings && WindowActivation.PresenceOf(settings.Handle) == WorkspacePresence.Foreground;

    /// <summary>
    /// The window a picker or a dialog belongs to (ADR-007, "The Settings window"): the Settings window while it is the
    /// one in front, which is where a button that asked for it was, else the drawer, so a picker is never owned by a
    /// drawer that may be hidden.
    /// </summary>
    private nint OwnerWindow() =>
        _settingsWindow is { } settings && SettingsInFront() ? WindowNative.GetWindowHandle(settings)
        : _window is null ? 0
        : WindowNative.GetWindowHandle(_window);

    /// <summary>
    /// Why a global shortcut is not active, from the hotkey's owner; <see langword="null"/> when it is, or is off by
    /// choice. Shown in Settings now, if open, and whenever it is opened.
    /// </summary>
    private void ShowHotkeyMessage(GlobalAction action, string? message)
    {
        _hotkeyMessages[action] = message;
        _settingsWindow?.Page.ShowHotkeyMessage(action, message);
    }

    /// <summary>
    /// Opens Settings, or focuses it when it is open (#386): the header button, <c>Ctrl+,</c> and the tray's Settings…
    /// all come here. It is a window of its own, so the drawer is neither shown nor touched. Made on the first open and
    /// only then; closing it hides it (D3), and the next open shows the same window again, re-placed, re-themed and with
    /// the stored values shown again. Ignored while the application is closing, and over an exclusive full-screen
    /// application, as a show is (ADR-007, #287).
    /// </summary>
    private void OpenSettingsWindow()
    {
        if (_closing || _settings is null || _window is null || _preferences is null)
        {
            return;
        }

        if (!WindowCoordinator.MayTakeActivation())
        {
            Trace.WriteLine("Noto.Settings open dropped=fullscreen");
            return;
        }

        if (_settingsWindow is { IsShown: true } open)
        {
            // Shown already (a minimized one is restored): brought forward and given the keyboard.
            _ = WindowActivation.BringToForeground(open.Handle);
            open.Activate();
            open.FocusPages();
            return;
        }

        if (_settingsWindow is { } kept)
        {
            // Hidden by its close: the same window, shown again. The display and the drawer may have moved, the theme may have
            // changed, and so may what it shows (the side by its chord, Dock, a theme file, Start with Windows, a backup's
            // state): the page shows the stored values again, which is its own show path, memory reads and the theme list.
            kept.ApplyTheme(ThemeFor(_preferences.Theme));
            kept.Page.Show(_settings, _hotkeyMessages);
            PlaceSettingsWindow(kept);
            kept.Reveal();
        }
        else
        {
            var window = new SettingsWindow(_settings, _hotkeyMessages);
            _settingsWindow = window;
            window.Page.Imported += (_, _) => _main?.RefreshAfterImport();
            window.Page.WelcomeRequested += (_, _) => ShowWelcomeInDrawer();
            window.Hiding += (_, _) => BringDrawerForwardFromSettings();
            window.Hidden += (_, _) => OnSettingsWindowHidden();
            window.ApplyTheme(ThemeFor(_preferences.Theme));
            PlaceSettingsWindow(window);
            window.Activate();
            window.FocusPages();
        }

        // Noto is shown now as far as the Open Bar and the memory trim go (D6).
        ApplyOpenBar(_preferences);
        Trace.WriteLine("Noto.Settings opened");
    }

    /// <summary>
    /// Puts the window on the free part of the display the drawer is on (ADR-007, D4): the dock area less the drawer's
    /// rectangle when it is shown, by <see cref="SettingsWindowPlacement"/>. Unplaced, it stays where Windows opened it.
    /// </summary>
    private void PlaceSettingsWindow(SettingsWindow window)
    {
        if (_windowHandle is null || _window is null)
        {
            return;
        }

        try
        {
            DisplayMonitor monitor = DisplayMonitors.ForWindow(_windowHandle);
            WindowPlacement area = _docked is { } docked ? monitor.DockAreaPlacement(docked.Edge, docked.Reserved) : monitor.WorkAreaPlacement;
            PixelRect? drawer = WindowActivation.PresenceOf(_windowHandle) is WorkspacePresence.Foreground or WorkspacePresence.Background
                ? WindowFrame.VisibleFrame(WindowNative.GetWindowHandle(_window))
                : null;

            (double wantedWidth, double wantedHeight) = window.WantedDip;
            (double minWidth, double minHeight) = SettingsWindow.MinimumDip;
            int minWidthPx = area.DipToPixels(minWidth);
            int minHeightPx = area.DipToPixels(minHeight);

            SettingsWindowPlace place = SettingsWindowPlacement.Place(
                area.Bounds, drawer, area.DipToPixels(wantedWidth), area.DipToPixels(wantedHeight), minWidthPx, minHeightPx);
            window.Place(place, minWidthPx, minHeightPx);
            Trace.WriteLine($"Noto.Settings placed raise={place.RaiseWhileActive} drawer={drawer.HasValue}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or COMException)
        {
            // Left where Windows put it: shown, only not placed clear of the drawer.
            Debug.WriteLine($"Placing the Settings window failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// Before the Settings window is hidden: the drawer, when it is on screen, comes forward from it. Windows would choose the
    /// next window itself, and at times it chose another application's (measured, Invoke-Settings.ps1 cases 5 and 30): that is
    /// leaving Noto, and the drawer hid with Settings. Only while Settings is in front, so nothing is taken from another application.
    /// </summary>
    private void BringDrawerForwardFromSettings()
    {
        if (!_closing && _windowHandle is { } drawer && SettingsInFront() && WindowActivation.PresenceOf(drawer) == WorkspacePresence.Background)
        {
            _ = WindowActivation.BringToForeground(drawer);
        }
    }

    private void OnSettingsWindowHidden()
    {
        if (_closing)
        {
            return;
        }

        // A hidden Settings window is not Noto shown (D6): a hidden Noto is trimmed again, and has its Open Bar back.
        TrimWhenHidden();

        if (_preferences is not null)
        {
            ApplyOpenBar(_preferences);
        }
    }

    /// <summary>
    /// Settings > About > Show tour (ADR-021, #386): the tour is a surface of the drawer, so the drawer is shown, as a
    /// launch shows it, and the tour is opened there. Settings stays open; the tour does not return to it.
    /// </summary>
    private void ShowWelcomeInDrawer()
    {
        if (ActivateFromTray(Environment.TickCount, "welcome") != WorkspaceAction.Dropped)
        {
            _main?.OpenWelcome();
        }
    }

    private Window? _window;

    /// <summary>
    /// The dock on <see cref="_window"/>. Held so its <c>Resized</c>
    /// subscription lives as long as the window; the subclass itself is
    /// removed by Windows' own <c>WM_NCDESTROY</c>.
    /// </summary>
    private DockedWindow? _docked;

    /// <summary>
    /// The global activation hotkey, or <see langword="null"/> when it is
    /// disabled or Windows refused it. Owned for the life of the process and
    /// disposed when the workspace window closes.
    /// </summary>
    private GlobalHotkey? _hotkey;

    /// <summary>The global new-note hotkey (F17, #156), or <see langword="null"/> when off or refused; owned as <see cref="_hotkey"/> is.</summary>
    private GlobalHotkey? _newNoteHotkey;

    /// <summary>The global note-from-clipboard hotkey (F18, #157), or <see langword="null"/> when off or refused.</summary>
    private GlobalHotkey? _clipboardNoteHotkey;

    /// <summary>The global search hotkey (F21, #159), or <see langword="null"/> when off or refused.</summary>
    private GlobalHotkey? _searchHotkey;

    /// <summary>The global change-side hotkey (#198), or <see langword="null"/> when off or refused.</summary>
    private GlobalHotkey? _changeSideHotkey;

    /// <summary>The global keep-open hotkey (#198), or <see langword="null"/> when off or refused.</summary>
    private GlobalHotkey? _keepOpenHotkey;

    /// <summary>The stored preferences, for the change-side hotkey to write the side through (#198); set once at launch.</summary>
    private WorkspacePreferences? _preferences;

    private GlobalHotkey? HotkeyOf(GlobalAction action) => action switch
    {
        GlobalAction.NewNote => _newNoteHotkey,
        GlobalAction.NoteFromClipboard => _clipboardNoteHotkey,
        GlobalAction.Search => _searchHotkey,
        GlobalAction.ChangeSide => _changeSideHotkey,
        GlobalAction.KeepOpen => _keepOpenHotkey,
        _ => _hotkey,
    };

    private void SetHotkeyOf(GlobalAction action, GlobalHotkey? hotkey)
    {
        switch (action)
        {
            case GlobalAction.NewNote:
                _newNoteHotkey = hotkey;
                break;
            case GlobalAction.NoteFromClipboard:
                _clipboardNoteHotkey = hotkey;
                break;
            case GlobalAction.Search:
                _searchHotkey = hotkey;
                break;
            case GlobalAction.ChangeSide:
                _changeSideHotkey = hotkey;
                break;
            case GlobalAction.KeepOpen:
                _keepOpenHotkey = hotkey;
                break;
            default:
                _hotkey = hotkey;
                break;
        }
    }

    /// <summary>The workspace window's handle, for the hotkey to bring it forward.</summary>
    private WindowHandle? _windowHandle;

    /// <summary>The show/hide lifecycle; <see langword="null"/> when docking failed.</summary>
    private WindowCoordinator? _coordinator;

    /// <summary>
    /// Hot Side and drag to reveal's pointer hook (#185, ADR-007 §9): <see langword="null"/> while both are off, so
    /// there is no hook at all, or when Windows refused it.
    /// </summary>
    private EdgePointer? _edgePointer;

    /// <summary>
    /// The Open Bar (#185 part 2, ADR-007 §10): <see langword="null"/> while it is off, so there is no window at all, or
    /// when Windows refused it.
    /// </summary>
    private OpenBarWindow? _openBar;

    /// <summary>Which data root this process owns (A17).</summary>
    private InstanceKey? _instanceKey;

    /// <summary>Ownership of the data root, held until the window closes.</summary>
    private InstanceOwnership? _ownership;

    /// <summary>
    /// Where later launches hand their requests over; <see langword="null"/>
    /// when Windows refused it (the name squatted), in which case they cannot
    /// reach this process and say so.
    /// </summary>
    private ActivationPipeServer? _activationPipe;

    /// <summary>At most one launch request waiting for the UI thread.</summary>
    private readonly PendingLaunch _pendingLaunch = new();

    /// <summary>Later launches' links (#192), waiting for <see cref="RunPendingLaunch"/>, oldest first.</summary>
    private readonly ConcurrentQueue<AutomationRequest> _automation = new();

    /// <summary>How many links may wait for the UI thread at once; later ones are dropped, and traced.</summary>
    private const int MaxWaitingAutomation = 16;

    /// <summary>A close that will go ahead has begun: no activation starts after it.</summary>
    private volatile bool _closing;

    /// <summary>Exit code after a failure reached a last-chance boundary (#10). 2 and 3 are A17's refusals.</summary>
    private const int FailedExitCode = 4;

    /// <summary>Exit code when the database could not be opened or brought up to date (#10).</summary>
    private const int StartupFailedExitCode = 5;

    /// <summary>How long a failure on another thread waits for the UI thread to save the open note.</summary>
    private static readonly TimeSpan FailureSaveTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Windows' colours, for the "System" theme (F2): read when applied, and its changes followed.</summary>
    private static readonly UISettings SystemColors = new();

    /// <summary>The last-chance boundaries' one handling of a failure (#10).</summary>
    private FailureBoundary? _failures;

    /// <summary>The record of recent failures (F16), once this process owns the data root.</summary>
    private string? _failuresFile;

    /// <summary>How long this process has run: a failure soon after a start is a failure to start (F16).</summary>
    private readonly System.Diagnostics.Stopwatch _sinceStart = System.Diagnostics.Stopwatch.StartNew();

    /// <summary>The note database, released last when Noto ends, so no handle on it outlives the final write.</summary>
    private NotoDatabase? _database;

    /// <summary>
    /// The notification-area icon (#16 slice 7), or <see langword="null"/> when
    /// Windows refused its window. Removed first when the window closes.
    /// </summary>
    private TrayIcon? _tray;

    /// <summary>The workspace window, for the session's end to save its unsaved text.</summary>
    private MainWindow? _main;

    /// <summary>What Settings may change (#386); set once at launch. Without it, Settings does not open.</summary>
    private SettingsContext? _settings;

    /// <summary>
    /// The Settings window while it is open; <see langword="null"/> otherwise (ADR-007, "The Settings window"). Made when
    /// Settings is first opened and gone when it is closed, so nothing of it exists at launch or after.
    /// </summary>
    private SettingsWindow? _settingsWindow;

    // Why each global shortcut is not active, kept so a Settings window opened later shows it too.
    private readonly Dictionary<GlobalAction, string?> _hotkeyMessages = [];

    /// <summary>Theme files' colours on the design system's brushes (#269), applied when the chosen one changes.</summary>
    private ThemeColors? _themes;

    /// <summary>
    /// This executable's registration to start at sign-in (#94, ADR-015), read
    /// from Windows each time; <see langword="null"/> when the executable's path
    /// is unknown.
    /// </summary>
    private LoginRegistration? _login;

    // Set by Restart: the process starts Noto again once everything is released.
    private bool _restartAfterRelease;

    public App()
    {
        // ADR-008: Velopack starts Noto with --veloapp-<hook> to run its install, update and uninstall hooks; they run
        // here, first, and end the process. Only then: Velopack's start-up code logs every start it sees to a file of
        // its own, which an ordinary start must not leave behind. No update is ever looked for or applied (v0.1 has no
        // network access). Uninstall removes the start-with-Windows entry when it is this copy's, and never the notes:
        // they are not in the install folder. #192 (ADR-022): install and update register the noto:// scheme for this
        // copy, per user; uninstall removes it when it opens this copy. Only an installed copy runs a hook, so a build
        // or a portable copy never registers.
        if (InstalledCopy.IsHook(Environment.GetCommandLineArgs()))
        {
            VelopackApp.Build()
                .SetAutoApplyOnStartup(false)
                .OnAfterInstallFastCallback(version => RegisterScheme())
                .OnAfterUpdateFastCallback(version => RegisterScheme())
                .OnBeforeUninstallFastCallback(version =>
                {
                    if (Environment.ProcessPath is { } executable)
                    {
                        _ = LoginRegistration.ForCurrentUser(executable).RemoveIfThis();
                        _ = ProtocolRegistration.ForCurrentUser(executable).RemoveIfThis();
                    }
                })
                .Run();
        }

        _ = InstalledCopy.TakeShortcutIdentity(Environment.ProcessPath);

        InitializeComponent();

        // High contrast (ADR-011): the design system gives every text and fill its own system colour in the
        // HighContrast theme, and a selected row is HighlightText on Highlight. Left on, the framework's automatic
        // adjustment redraws text over a backplate in the window colour, so that row's text came out white on black
        // inside the Highlight fill (measured). Set before any window exists; every element defers to it
        // (ElementHighContrastAdjustment.Application, its default), the settings page created later included.
        HighContrastAdjustment = ApplicationHighContrastAdjustment.None;
    }

    /// <summary>Points the <c>noto://</c> scheme at this installed copy (#192): Velopack's install and update hooks.</summary>
    private static void RegisterScheme()
    {
        if (Environment.ProcessPath is { } executable)
        {
            _ = ProtocolRegistration.ForCurrentUser(executable).Register();
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The real user database, in the real location — %LOCALAPPDATA%\Noto.
        // A spike against a temporary file would prove nothing about the
        // application actually starting.
        //
        // --data-root=<path> is not a product feature. It points one process
        // at an isolated data folder so a scripted run can exercise real
        // SQLite persistence — restart included — without touching the
        // user's notes or settings. Without it, startup is exactly as before.
        string[] commandLine = Environment.GetCommandLineArgs();

        // ADR-015: started by Windows at sign-in. A hidden start: nothing is
        // shown until the user asks, and a running Noto is left alone.
        bool login = commandLine.Contains(LoginRegistration.LoginSwitch);
        string? dataRoot = commandLine
            .FirstOrDefault(a => a.StartsWith(DataRootSwitch, StringComparison.Ordinal))?[DataRootSwitch.Length..];

        // #192 (ADR-022): a noto:// link or a command-line verb, read once by the one parser. A refusal is traced and
        // the launch goes on as a plain one; a start at sign-in never acts on one, since it never shows anything.
        AutomationRequest? automation = login ? null : ReadAutomation(commandLine);

        var paths = string.IsNullOrWhiteSpace(dataRoot)
            ? NotoStoragePaths.ForCurrentUser()
            : NotoStoragePaths.At(dataRoot);

        // Required before opening the database. SQLite creates the FILE on
        // demand but never its parent DIRECTORY, so a first run on a clean
        // machine fails with "unable to open database file" without this.
        paths.EnsureCreated();

        // #7: the log exists before the database and settings, so their
        // failures reach it. It writes only typed events (IStorageLog) at
        // Information until settings are read; creating it does no I/O, so a
        // second launch that hands off below costs nothing here. The Trace
        // lines elsewhere are a separate channel: the runtime validation
        // harness reads them.
        var log = new RollingFileLog(paths.LogsDirectory);

        // #10: the last-chance boundaries. The first failure is recorded, the
        // open note saved once and the application ended through its one
        // shutdown transition; any later one, on any thread, does nothing
        // (FailureBoundary). Not fatal in .NET, an unobserved task is only
        // recorded.
        _failures = new FailureBoundary(log, SaveOnFailure, ExitAfterFailure);
        UiWork.OnFailure = exception => _failures.Fail(UnhandledSource.UiThread, exception);
        UnhandledException += (_, e) =>
        {
            // Handled here, so WinUI does not tear the process down mid-save:
            // ExitAfterFailure ends it once the failure is recorded.
            e.Handled = true;
            _failures.Fail(UnhandledSource.UiThread, e.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                _failures.Fail(UnhandledSource.OtherThread, exception);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) => log.UnobservedTaskException(ExceptionSummary.From(e.Exception));

        // A17 (ADR-013): decide who owns this data root before anything opens
        // it. A second launch hands its request to the owner and exits here —
        // no database, no window.
        if (!(login ? ClaimForLogin(paths) : ClaimDataRoot(paths, automation)))
        {
            return;
        }

        // F16 (#10): a Noto failing at every start stops instead of failing again. Read once this process owns the data
        // root, before anything opens. At sign-in it ends quietly (never a message there); otherwise the user decides.
        _failuresFile = paths.FailuresFile;

        if (CrashLoop.IsLoop(FailureHistory.Read(paths.FailuresFile), TimeProvider.System.GetUtcNow()))
        {
            bool startAnyway = !login && StartupNotice.Ask(CrashLoopMessage.For(paths.Root));
            log.CrashLoopStopped(login, startAnyway);

            if (!startAnyway)
            {
                ReleaseResources();
                Environment.Exit(StartupFailedExitCode);
                return;
            }

            FailureHistory.Clear(paths.FailuresFile);
        }

        // Before the database and the window, so a launch arriving during
        // startup is taken now and acted on once the window exists.
        StartActivationPipe();

        // A restore committed before the last restart replaces the workspace here (ADR-020 §3): this process owns the
        // data root and nothing has opened the database yet. It is the old workspace or the new one, never a mix.
        RestoreOutcome restored = PendingRestore.ApplyIfPending(paths, TimeProvider.System);

        var database = new NotoDatabase(paths.DatabaseFile, log);
        _database = database;

        // Creates the file on first run and applies any pending migration. A
        // database that cannot be opened or brought up to date is refused with
        // a message naming the file, never a crash (#10); the log records
        // only why. Whether it was created now decides the welcome (ADR-021).
        bool created;
        try
        {
            created = database.Initialize();
        }
        catch (StorageException ex)
        {
            log.StartupFailed(ex.Reason, ExceptionSummary.From(ex));
            StartupNotice.Show(StartupFailureMessage.For(ex.Reason, paths.DatabaseFile));
            ReleaseResources();
            Environment.Exit(StartupFailedExitCode);
            return;
        }

        // Repositories are stateless over the database; each call opens and
        // disposes its own connection (NotoDatabase.OpenConnection), so a
        // single instance is safe to share and there is nothing to dispose at
        // shutdown — NotoDatabase deliberately holds no connection between
        // calls and is not IDisposable.
        var folders = new SqliteFolderRepository(database);
        var notes = new SqliteNoteRepository(database);

        // The images beside the notes (ADR-019 §4). Files no note refers to any more, and older than the sweep's grace,
        // are removed once, off the UI thread, after startup.
        var images = new AttachmentStore(paths.AttachmentsDirectory);
        _ = Task.Run(() => images.SweepUnreferenced(database, DateTimeOffset.UtcNow));

        // Phase 1 (architecture-overview.md §startup): settings are read once,
        // before any window, because the things that depend on them — hotkey
        // registration, the tray — run before the first frame. Every later
        // read is served from memory.
        //
        // Load never throws. A settings failure leaves this session on
        // defaults rather than stopping startup (#9); the database itself
        // failing is a different decision, already made above by Initialize.
        //
        // Not passed to MainWindow: none of its surfaces reads a setting. The
        // dock below reads the edge and width through WorkspacePreferences.
        var settings = new SqliteSettingsStore(database, log);
        settings.Load();

        log.Level = settings.Read(SettingKeys.DiagnosticsLogLevel);
        settings.SettingChanged += (_, e) =>
        {
            if (e.Key == SettingKeys.DiagnosticsLogLevel)
            {
                log.Level = settings.Read(SettingKeys.DiagnosticsLogLevel);
            }
        };

        // Phase 1 (architecture-overview.md §startup): the hotkey is
        // registered before any window exists, on its own message-only
        // window, so it does not depend on the workspace window's lifetime.
        _hotkey = StartHotkey(settings, GlobalAction.ShowHide, out string? hotkeyRefusal);
        _newNoteHotkey = StartHotkey(settings, GlobalAction.NewNote, out string? newNoteRefusal);
        _clipboardNoteHotkey = StartHotkey(settings, GlobalAction.NoteFromClipboard, out string? clipboardNoteRefusal);
        _searchHotkey = StartHotkey(settings, GlobalAction.Search, out string? searchRefusal);
        _changeSideHotkey = StartHotkey(settings, GlobalAction.ChangeSide, out string? changeSideRefusal);
        _keepOpenHotkey = StartHotkey(settings, GlobalAction.KeepOpen, out string? keepOpenRefusal);

        // One clock for every handler: two SystemClock reads inside a single
        // user action could straddle a tick and stamp two rows differently.
        IClock clock = SystemClock.Instance;

        var preferences = new WorkspacePreferences(settings);
        _preferences = preferences;

        // The welcome (ADR-021): only a workspace created by this start, or one whose welcome is still owed, and only
        // while it holds nothing. Whether it holds anything is asked only then, so every other start reads no row.
        var onboarding = new Onboarding(settings);
        bool welcome = onboarding.ShowAtStart(
            created,
            restored == RestoreOutcome.Applied,
            () => Onboarding.HoldsAnything(folders, notes));

        // Start with Windows (#94): Windows' own registration, read and set by the tray and by Settings alike, so
        // there is one source of truth and it is Windows'.
        _login = Environment.ProcessPath is string executable ? LoginRegistration.ForCurrentUser(executable) : null;

        // #21: every mutation the window makes is dispatched. The registry names each command, its handler and, for
        // CreateNote, CreateFolder and RenameFolder (P1.2) and the Phase B commands, its event; nothing is
        // discovered. A subscriber's failure is logged as types only.
        var commands = new CommandRegistry()
            .Register<CreateFolder, CommandResult<FolderId>, FolderCreated>(
                new CreateFolderHandler(folders, clock).Handle,
                static (_, result) => new FolderCreated(result.Value))
            .Register<RenameFolder, CommandResult, FolderRenamed>(
                new RenameFolderHandler(folders, clock).Handle,
                static (command, _) => new FolderRenamed(command.FolderId))
            .Register<UpdateNoteContent, CommandResult>(new UpdateNoteContentHandler(notes, clock).Handle)
            .Register<CreateNote, CommandResult<NoteId>, NoteCreated>(
                new CreateNoteHandler(notes, clock).Handle,
                static (command, result) => new NoteCreated(result.Value, command.FolderId))
            .Register<DuplicateNote, CommandResult<NoteId>>(new DuplicateNoteHandler(notes, clock).Handle)
            .Register<DuplicateFolder, CommandResult<FolderId>>(new DuplicateFolderHandler(folders, notes, clock).Handle)
            .Register<DeleteNote, CommandResult>(new DeleteNoteHandler(notes, clock).Handle)
            .Register<MoveNoteToFolder, CommandResult, NoteMoved>(
                new MoveNoteToFolderHandler(notes, clock).Handle,
                static (command, _) => new NoteMoved(command.NoteId, command.TargetFolderId))
            .Register<PinNote, CommandResult, NotePinChanged>(
                new PinNoteHandler(notes, clock).Handle,
                static (command, _) => new NotePinChanged(command.NoteId, true))
            .Register<UnpinNote, CommandResult, NotePinChanged>(
                new UnpinNoteHandler(notes, clock).Handle,
                static (command, _) => new NotePinChanged(command.NoteId, false))
            .Register<FoldNote, CommandResult, NoteFoldChanged>(
                new FoldNoteHandler(notes, clock).Handle,
                static (command, _) => new NoteFoldChanged(command.NoteId, true))
            .Register<UnfoldNote, CommandResult, NoteFoldChanged>(
                new UnfoldNoteHandler(notes, clock).Handle,
                static (command, _) => new NoteFoldChanged(command.NoteId, false))
            .Register<SetNoteColor, CommandResult>(new SetNoteColorHandler(notes, clock).Handle)
            .Register<SetNoteMode, CommandResult>(new SetNoteModeHandler(notes, clock).Handle)
            .Register<FoldNotesInFolder, CommandResult<int>, NotesFoldedInFolder>(
                new FoldNotesInFolderHandler(notes, clock).Handle,
                static (command, result) => new NotesFoldedInFolder(command.FolderId, command.Folded, result.Value))
            .Register<PinFolder, CommandResult, FolderPinChanged>(
                new PinFolderHandler(folders, clock).Handle,
                static (command, _) => new FolderPinChanged(command.FolderId, true))
            .Register<UnpinFolder, CommandResult, FolderPinChanged>(
                new UnpinFolderHandler(folders, clock).Handle,
                static (command, _) => new FolderPinChanged(command.FolderId, false))
            .Register<SetFolderNoteSort, CommandResult>(new SetFolderNoteSortHandler(folders, clock).Handle)
            .Register<ReorderNote, CommandResult, NoteReordered>(
                new ReorderNoteHandler(notes, clock).Handle,
                static (command, _) => new NoteReordered(command.NoteId))
            .Register<ReorderFolder, CommandResult, FolderReordered>(
                new ReorderFolderHandler(folders, clock).Handle,
                static (command, _) => new FolderReordered(command.FolderId))
            .Register<DeleteFolder, CommandResult, FolderDeleted>(
                new DeleteFolderHandler(folders, clock).Handle,
                static (command, _) => new FolderDeleted(command.FolderId))
            .Register<RestoreFolder, CommandResult, FolderRestored>(
                new RestoreFolderHandler(folders, clock).Handle,
                static (command, _) => new FolderRestored(command.FolderId))
            .Register<RestoreNote, CommandResult>(new RestoreNoteHandler(notes, clock).Handle)
            .Register<RestoreNoteToFolder, CommandResult, NoteRestored>(
                new RestoreNoteToFolderHandler(notes, clock).Handle,
                static (command, _) => new NoteRestored(command.NoteId, command.FolderId))
            .Register<PurgeNote, CommandResult, NotePurged>(
                new PurgeNoteHandler(notes).Handle,
                static (command, _) => new NotePurged(command.NoteId))
            .Register<PurgeFolder, CommandResult, FolderPurged>(
                new PurgeFolderHandler(folders).Handle,
                static (command, _) => new FolderPurged(command.FolderId))
            .Register<EmptyRecycleBin, CommandResult<RecycleBinPurge>, RecycleBinEmptied>(
                new EmptyRecycleBinHandler(folders).Handle,
                static (_, result) => new RecycleBinEmptied(result.Value.NotesPurged, result.Value.FoldersPurged, result.Value.FoldersKept.Count));
        var events = new EventHub(failure => log.EventSubscriberFailed(failure));

        // Recent folders (B11) are a move's after-effect, not part of it: recorded once the move has committed, so a
        // settings write never extends the move's transaction and a failed one never fails the move.
        var listFolders = new ListFoldersQuery(folders, notes);
        _ = events.Subscribe<NoteMoved>(e => preferences.RememberMoveTarget(e.FolderId, listFolders.Execute()));

        var dispatcher = new CommandDispatcher(commands, events);

        // Backup, restore, export and import (ADR-020): the window and the editor are reached through the fields, set
        // below, because they need it at construction.
        var portability = new DataPortability(
            paths,
            database,
            images,
            OwnerWindow,
            () => _main?.SaveBeforeHide() ?? true,
            Restart);

        // Theme files (#269, ADR-023 §6): Noto's own colours recorded before any theme, so Default can be set back.
        var themes = new ThemeColors(new ThemeStore(paths.ThemesDirectory), OwnerWindow);
        _themes = themes;

        // What Settings may change (#386): the Settings window, created when it is first opened, is handed this.
        _settings = new SettingsContext(
            portability,
            preferences,
            () => _login?.State(),
            on => SetLoginStartup(on, "settings"),
            () => ShellLaunch.OpenFolder(paths.Root),
            () => Directory.Exists(paths.LogsDirectory),
            () => ShellLaunch.OpenFolder(paths.LogsDirectory),
            ShellLaunch.OpenStartupAppsSettings,
            (action, chord) => RebindHotkey(action, chord, preferences),
            SuspendHotkey,
            (action, pressed) => ObserveRecorderKeys(action, pressed, preferences),
            themes);

        var main = new MainWindow(
            listFolders,
            new NoteStackSession(new ListNotesInFolderQuery(notes), dispatcher),
            dispatcher)
        {
            Escape = preferences.Escape,
            SingleClickOpen = preferences.SingleClickOpen,
            RecyclesImportedFiles = preferences.RecycleImportedFiles,
            CtrlEnterHides = preferences.CtrlEnterHides,
            NewNotePlacement = preferences.NewNotePlacement,
            NewNoteMode = preferences.NewNoteMode,
            AskFolder = preferences.AskFolder,
            NewNoteColor = preferences.NewNoteColor,
            RecentMoveFolders = () => preferences.RecentMoveFolders,

            // Folder history (#193): its own list, not the move list's; a failed write never stops a folder opening.
            RecentOpenedFolders = () => preferences.RecentOpenedFolders,
            FolderOpened = (folder, existing) => preferences.RememberOpenedFolder(folder, existing),
            OpenLastFolderOnStart = preferences.OpenLastFolder,
            Search = new SearchWorkspaceQuery(notes, folders),
            Images = images,
            Bin = new RecycleBin(
                new ListDeletedFoldersQuery(folders),
                new ListDeletedNotesQuery(notes),
                listFolders,
                new ListNotesInFolderQuery(notes),
                dispatcher),
        };

        main.Portability = portability;

        // The welcome, telling the shortcut as it is when it opens; how it ended is recorded, and only that.
        main.WelcomeTour = () => WelcomeTour.For(preferences.HotkeyEnabled ? preferences.HotkeyBinding : null, preferences.SingleClickOpen);
        main.WelcomeEnded = outcome => _ = outcome == WelcomeState.Completed ? onboarding.Complete() : onboarding.Skip();
        main.WelcomeAtStart = welcome;

        // #415: a new workspace is left with a folder to write in, and is offered a start with Windows, off until chosen.
        main.FirstFolder = () => onboarding.TakeFirstFolder(() => Onboarding.HoldsAnything(folders, notes)) ? Onboarding.FirstFolderName : null;
        main.LoginStartup = new LoginStartupChoice(() => _login?.State(), SetLoginStartupFromWelcome);

        // #192: this start's link or verb, done once the folder list has first loaded, as a later launch's is.
        if (automation is not null)
        {
            main.RunAutomation(automation);
        }

        // What the last start's restore did, said where the user is looking when Noto opens.
        main.ShowRestoreOutcome(restored);

        // The theme file's colours (#269), then the mode, before the first frame, so neither is preceded by another. One
        // that can't be read leaves Noto's own colours and says so once, where Noto opens.
        themes.Apply(preferences.ThemeFile, main.Drawer);
        if (themes.Notice is { } themeNotice)
        {
            main.ShowStartNotice(themeNotice);
        }

        ApplyTheme(main, preferences.Theme);

        // The note text's font and size (F13, #154), from the first frame; the size shortcuts write the stored size,
        // which comes back here as any change does.
        main.ApplyNoteText(preferences.NoteFont, preferences.NoteSize);

        // Its line height and paragraph spacing (#234), from the first frame too.
        NoteSpacing.Apply(preferences.LineHeight, preferences.ParagraphSpacing);
        NoteEditorHost.FormatToolbarPlacement = preferences.FormatToolbar;

        // File shortcuts and what a file dropped into a note becomes (#196).
        main.ApplyFileLinks(preferences.FileLinks);
        NoteEditorHost.PictureDrops = preferences.PictureDrop;
        NoteEditorHost.TextFileDrops = preferences.TextFileDrop;
        NoteEditorHost.PastesCodeBlock = preferences.PasteCodeBlock;
        NoteEditorHost.MovesCheckedTasks = preferences.CheckedTasksToBottom;

        // How a note is saved or copied as a picture (#254), as Settings › Export pictures has it.
        main.PictureExport = preferences.PictureExport;
        // What a card's colour swatch copies (#257).
        MarkdownReadView.ColorCopyFormat = preferences.ColorCopyFormat;
        main.StepNoteSize = direction =>
        {
            double next = NoteText.Step(preferences.NoteSize, direction);
            return preferences.SetNoteSize(next) ? next : null;
        };

        // How a coloured card shows its colour (#191), from the first frame.
        main.ApplyNoteColorStyle(preferences.NoteColorStyle);

        // Whether a #rrggbb code shows its chip on the card (#245), from the first frame.
        MarkdownReadView.ShowsColorChips = preferences.ColorChips;

        // "System" follows Windows when its app mode changes (F2). Raised off the UI thread.
        SystemColors.ColorValuesChanged += (_, _) => _ = main.DispatcherQueue.TryEnqueueGuarded(() => ApplyTheme(main, preferences.Theme));

        // A chord refused at launch is reported where the user can act on it: in Settings (ADR-007).
        ShowHotkeyMessage(GlobalAction.ShowHide, hotkeyRefusal);
        ShowHotkeyMessage(GlobalAction.NewNote, newNoteRefusal);
        ShowHotkeyMessage(GlobalAction.NoteFromClipboard, clipboardNoteRefusal);
        ShowHotkeyMessage(GlobalAction.Search, searchRefusal);
        ShowHotkeyMessage(GlobalAction.ChangeSide, changeSideRefusal);
        ShowHotkeyMessage(GlobalAction.KeepOpen, keepOpenRefusal);

        // #16 slice 6: the window's own ways of putting itself away go to the
        // coordinator, like every other request; the window never hides
        // itself. Pin changes only the coordinator's session state.
        main.DismissRequested += (_, _) => OnDismissRequested();
        main.SettingsRequested += (_, _) => OpenSettingsWindow();
        main.PinChanged += (_, pinned) =>
        {
            if (_coordinator is not null)
            {
                _coordinator.Pinned = pinned;
            }
        };
        // #203: the header's Dock toggle writes the stored setting; the setting's change applies it (OnSettingChanged). A write
        // that fails puts the toggle back to what is stored.
        main.DockChanged += (_, on) =>
        {
            if (!preferences.SetDock(on))
            {
                main.SetDock(preferences.Dock);
            }
        };
        main.SetDock(preferences.Dock);
        // #248: the print dialog holds the drawer open until its task completes; the user's pin is left alone.
        main.HoldOpenChanged += (_, held) =>
        {
            if (_coordinator is not null)
            {
                _coordinator.HeldOpen = held;
            }
        };
        _window = main;
        _main = main;

        _windowHandle = WindowHandle.FromHwnd(WindowNative.GetWindowHandle(_window));

        // #95: the window's icon — its taskbar button and Alt+Tab — is Noto's
        // own, the same file the executable embeds and the tray loads.
        string icon = Path.Join(AppContext.BaseDirectory, "Assets", "Noto.ico");

        if (File.Exists(icon))
        {
            _window.AppWindow.SetIcon(icon);
        }

        // The one end of the application (ADR-014): Alt+F4, the taskbar's
        // Close, the tray's Quit and the session ending all arrive here,
        // through AppWindow.Closing. Raised once, when the window is
        // destroyed; every disposal below is idempotent besides.
        _window.Closed += (_, _) =>
        {
            ReleaseResources();

            // Everything is saved and released (the database too): the process ends now, not in the framework's
            // teardown, which can fault after this point (ProcessEnd, R17).
            ProcessEnd.Now(0);
        };

        // After MainWindow's own Closing handler, which may cancel the close
        // to keep unsaved text: only a close that goes ahead stops activation.
        // From here a later launch is told Noto is shutting down, and waits to
        // take over instead of handing its request to a closing window.
        //
        // The one shutdown transition (ADR-014), entered once. A second close
        // request can raise Closing again before the window is gone — measured
        // under Restart Manager, which sends its own WM_CLOSE after the one the
        // session's end posts — and must change nothing.
        _window.AppWindow.Closing += (_, e) =>
        {
            if (!e.Cancel)
            {
                BeginShutdownOnce();
            }
        };

        // A login start never activates the window: it is created, docked and
        // wired, but nothing is presented until the first toggle or launch
        // shows it (measured, #94 Phase 0: no frame, never in front).
        if (!login)
        {
            // F2 (#145): shown only once docked and drawn, then slid in as any show is; never the black frame of a
            // window not yet drawn. Cloaked straight after activating, in the same step, before DWM draws the next
            // frame: a window activated while cloaked is not put in front (measured), and Noto must start in front.
            _window.Activate();
            PresentWhenDrawn(main);
        }

        // After Activate: the inset is read from DWM's frame bounds, which
        // describe what is drawn, so they are read once the window is shown.
        // A hidden (login) start docks a window never shown; every show
        // re-docks against the display as it is then.
        // Reading them earlier gave the same result here, but is not relied
        // on. The window may appear at its default position for a moment.
        DockAtLaunch(_window, preferences);

        // Topmost is a shown-state invariant (parity A8), independent of
        // whether docking succeeded: an undocked window is still the
        // workspace the user summoned.
        WindowCoordinator.EnsureTopmost(_window);

        if (_docked is not null)
        {
            _coordinator = new WindowCoordinator(_window, _windowHandle, _docked, preferences, main.SaveBeforeHide, main.Motion)
            {
                HideOnDeactivation = preferences.HideOnDeactivation,
                CompanionInFront = SettingsInFront,
            };
            _docked.AppActivationChanged += (_, e) => OnAppActivationChanged(e);
            _docked.ReservationInvalidated += (_, _) => _coordinator?.OnReservationInvalidated();
            _coordinator.Hidden += (_, _) => TrimWhenHidden();

            // #203: Dock reserves the edge while shown. A login start is hidden, so it holds nothing until the first show.
            if (preferences.Dock)
            {
                _coordinator.SetDockMode(true);
            }

            // #185: the edge is read again whenever Noto is hidden, the one state a reveal starts from.
            _coordinator.Hidden += (_, _) => ApplyEdgeReveal(preferences);
            ApplyEdgeReveal(preferences);

            // #185 part 2: the Open Bar is there while Noto is hidden and goes whenever it is shown.
            _coordinator.Hidden += (_, _) => ApplyOpenBar(preferences);
            _coordinator.Shown += (_, _) => ApplyOpenBar(preferences);
            ApplyOpenBar(preferences);
        }

        // F22 (#160): a start at sign-in stays hidden; once its start-up work is done, it gives back what it is not using.
        TrimWhenHidden();

        // F15 (#15): automatic backups, checked a little after the start (never on its path), then when the next is due.
        _automaticBackup = () => BackupIfDue(portability, preferences);
        ScheduleAutomaticBackups(_window.DispatcherQueue);

        // Slice 1: a preference changed in Settings reaches the part of Noto that owns it, at once. After every owner
        // exists, so each change finds its owner wired.
        settings.SettingChanged += (_, e) => OnSettingChanged(e.Key, settings, preferences);

        // After the coordinator, so every callback finds the wiring final.
        // Callbacks are dispatched only after OnLaunched returns, so one made
        // during startup meets the startup rule (it never hides).
        StartTray(preferences);

        // Lets a scripted or CI run verify startup without a human closing the
        // window. Not a product feature.
        if (commandLine.Contains("--smoke-test"))
        {
            _ = _window.DispatcherQueue.TryEnqueueGuarded(Exit);
        }

#if DEBUG
        // Debug builds only (never Release): a fault on demand, so the
        // failure path (#10) can be checked against the real application.
        ArmFaultInjection(_window.DispatcherQueue, paths.Root);
#endif

        // Last: hotkey presses made before this point were made while Noto was
        // starting. They are delivered only after OnLaunched returns (measured)
        // and must not hide the window that has just appeared.
        _coordinator?.MarkReady();
    }

    /// <summary>
    /// Claims the data root (A17, ADR-013): owner, or a second launch that
    /// hands off and exits.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> when this process owns the root and starts
    /// normally. Otherwise the process is exiting: 0 handed off, 2 the owner
    /// could not be reached, 3 refused — the last two after a message box.
    /// </returns>
    /// <remarks>
    /// <c>Trace</c>, not <c>Debug</c>: these lines reach
    /// <c>OutputDebugString</c> in Release builds, which is where the runtime
    /// harness reads them. They name outcomes only — never a path.
    /// </remarks>
    private bool ClaimDataRoot(NotoStoragePaths paths, AutomationRequest? automation)
    {
        _instanceKey = InstanceKey.ForDataRoot(paths.Root);
        ActivationRequest handoff = ActivationRequest.For(automation);
        InstanceClaim claim = InstanceOwnership.Claim(_instanceKey, ProcessIdentity.IsElevated(), handoff, out _ownership);

        Trace.WriteLine(
            $"Noto.Instance claim outcome={claim.Outcome} refusal={claim.Refusal} tookOver={claim.TookOver} "
            + $"recovered={_ownership?.Recovered ?? false} kind={handoff.Kind} key={_instanceKey.PathHash}");

        if (claim.Outcome == ClaimOutcome.Owner)
        {
            return true;
        }

        if (RefusalMessage(claim) is string message)
        {
            StartupNotice.Show(message);
        }

        // Nothing is open: no database, no window. Exit now, with the code
        // that says why.
        Environment.Exit(claim.Outcome switch
        {
            ClaimOutcome.HandedOff => 0,
            ClaimOutcome.Unreachable => 2,
            _ => 3,
        });

        return false;
    }

    /// <summary>
    /// The claim of a login start (#94, ADR-015): ownership if the data root
    /// is free, and nothing else.
    /// </summary>
    /// <remarks>
    /// Never a handoff — handing off would show the running workspace, and a
    /// login start must never show anything. Never a message box at sign-in.
    /// Already owned: exit 0, leaving the owner as it is. Elevated: never owns
    /// (ADR-007 §8); exit 3, silently.
    /// </remarks>
    private bool ClaimForLogin(NotoStoragePaths paths)
    {
        _instanceKey = InstanceKey.ForDataRoot(paths.Root);
        bool elevated = ProcessIdentity.IsElevated();

        try
        {
            _ownership = elevated ? null : InstanceOwnership.TryAcquire(_instanceKey);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            _ownership = null;
        }

        Trace.WriteLine($"Noto.Instance login-claim owner={_ownership is not null} elevated={elevated} key={_instanceKey.PathHash}");

        if (_ownership is not null)
        {
            return true;
        }

        Environment.Exit(elevated ? 3 : 0);
        return false;
    }

    /// <summary>
    /// This launch's link or command-line verb (#192, ADR-022), or <see langword="null"/>: none, or refused. A refusal
    /// is traced by its reason and the verb's kind, never with the text it came with.
    /// </summary>
    private static AutomationRequest? ReadAutomation(string[] commandLine)
    {
        AutomationParse parsed = NotoCommandLine.Parse(commandLine[1..]);

        if (parsed.Refusal != AutomationRefusal.None)
        {
            Trace.WriteLine($"Noto.Automation refused reason={parsed.Refusal} from=start");
        }
        else if (parsed.Request is { } request)
        {
            Trace.WriteLine($"Noto.Automation read verb={request.GetType().Name} from=start");
        }

        return parsed.Request;
    }

    private static string? RefusalMessage(InstanceClaim claim) => (claim.Outcome, claim.Refusal) switch
    {
        (ClaimOutcome.HandedOff, _) => null,
        (ClaimOutcome.Unreachable, _) => "Another Noto instance could not be reached. Please close it or restart Noto.",
        (_, ClaimRefusal.Elevated) => "This Noto launch requires a normal-integrity process. Start Noto without \"Run as administrator\".",
        (_, ClaimRefusal.OtherSession) => "Noto is already running in another Windows session.",
        (_, ClaimRefusal.WrongUser) => "Noto could not verify the running instance, so it did not start a second one.",
        (_, ClaimRefusal.Rejected) => "The running Noto is a different version. Close it, then start Noto again.",
        _ => "Noto could not check for a running instance, so it did not start.",
    };

    /// <summary>
    /// Starts listening for later launches. A refusal — the name already
    /// taken — leaves this process the owner, unreachable by later launches;
    /// it is recorded, not fatal.
    /// </summary>
    private void StartActivationPipe()
    {
        DispatcherQueue ui = DispatcherQueue.GetForCurrentThread();

        PipeStartStatus status = ActivationPipeServer.Start(_instanceKey!, request => OnLaunchRequested(ui, request), out _activationPipe, out int error);

        Trace.WriteLine($"Noto.Instance pipe status={status} error={error} key={_instanceKey!.PathHash}");
    }

    /// <summary>
    /// A later launch's request, on the pipe's thread. Never touches the
    /// window: it is handed to the UI thread, folded into any request
    /// already waiting there. A link's request (#192) waits beside it, in order: those are not folded, since each
    /// asks for something of its own. The envelope has already checked it with the one parser (ADR-022).
    /// </summary>
    private ActivationReply OnLaunchRequested(DispatcherQueue ui, ActivationRequest request)
    {
        if (request.Kind == ActivationKind.Uri && NotoUri.Parse(request.Payload).Request is { } automation)
        {
            // Bounded: a flood of launches cannot grow it while the UI thread is busy. The launch itself still shows Noto.
            if (_automation.Count < MaxWaitingAutomation)
            {
                _automation.Enqueue(automation);
            }
            else
            {
                Trace.WriteLine($"Noto.Automation dropped verb={automation.GetType().Name} waiting={_automation.Count}");
            }
        }

        if (_pendingLaunch.Offer(Environment.TickCount) && !ui.TryEnqueueGuarded(RunPendingLaunch))
        {
            // The dispatcher is shutting down with the process.
            return ActivationReply.ShuttingDown;
        }

        return ActivationReply.Accepted;
    }

    /// <summary>
    /// The waiting launch, on the UI thread, through the one activation path:
    /// the coordinator, as a launch — which shows, restores or brings Noto
    /// forward and never hides it. Without a coordinator (docking failed) it
    /// falls back to bringing the window forward, as the hotkey does.
    /// </summary>
    private void RunPendingLaunch()
    {
        int requestTime = _pendingLaunch.Take();

        if (_closing)
        {
            return;
        }

        WorkspaceAction action = WorkspaceAction.Focus;

        if (_coordinator is not null)
        {
            action = _coordinator.OnActivationRequested(WorkspaceRequest.Launch, requestTime);
        }
        else if (_windowHandle is not null)
        {
            _ = WindowActivation.BringToForeground(_windowHandle);
        }

        Trace.WriteLine($"Noto.Instance launch action={action} key={_instanceKey?.PathHash}");

        // #192: then what each link asked, in the order the launches arrived; Noto is already shown for it. A launch
        // dropped over an exclusive full-screen application (ADR-007, #287) shows nothing, so nothing is done out of
        // sight (ADR-022) and the requests are not kept for a later show.
        while (_automation.TryDequeue(out AutomationRequest? automation))
        {
            if (action == WorkspaceAction.Dropped)
            {
                Trace.WriteLine($"Noto.Automation dropped reason=FullScreen verb={automation.GetType().Name}");
                continue;
            }

            _main?.RunAutomation(automation);
        }
    }

    /// <summary>
    /// Creates the tray window and adds the notification-area icon (#16 slice 7, ADR-014), unless the user's switch
    /// has it off (TR1). A refusal is recorded, not fatal: Noto runs without the icon, and without session-end
    /// saving, as before this slice.
    /// </summary>
    /// <remarks>
    /// <c>Trace</c> lines prefixed <c>Noto.Tray</c> and <c>Noto.Session</c>
    /// name outcomes only, never content, for the runtime harness.
    /// </remarks>
    private void StartTray(WorkspacePreferences preferences)
    {
        try
        {
            _tray = TrayIcon.Create("Noto", preferences.NotificationIcon);
        }
        catch (Win32Exception ex)
        {
            Trace.WriteLine($"Noto.Tray unavailable error={ex.NativeErrorCode}");
            return;
        }

        TrayIcon tray = _tray;
        tray.Invoked += (_, e) => OnTrayInvoked(e.ReceivedAt);
        tray.MenuRequested += (_, e) => OnTrayMenuRequested(tray, e);
        tray.SessionEnding += (_, e) => OnSessionEnding(e);
        tray.SessionEnded += (_, e) => OnSessionEnded(e.Ending);
        tray.Readded += (_, _) => Trace.WriteLine($"Noto.Tray readded added={tray.IsAdded} error={tray.LastError}");
        Trace.WriteLine($"Noto.Tray added={tray.IsAdded} error={tray.LastError} icon={(tray.HasOwnIcon ? "own" : "system")} shown={tray.IsShown}");
    }

    /// <summary>
    /// The notification-area switch (TR1), applied at once: adds or deletes the icon and nothing else. The tray's
    /// window, the session messages and Quit are the lifetime's and are not touched here.
    /// </summary>
    private void ApplyTrayIcon(WorkspacePreferences preferences)
    {
        if (_tray is not { } tray)
        {
            return;
        }

        if (preferences.NotificationIcon)
        {
            tray.Show();
        }
        else
        {
            tray.Hide();
        }

        Trace.WriteLine($"Noto.Tray icon shown={tray.IsShown} added={tray.IsAdded} error={tray.LastError}");
    }

    /// <summary>
    /// The icon was selected — a click, Enter or Space: a launch (ADR-014).
    /// </summary>
    /// <remarks>
    /// Not the toggle. On Windows 11 a new icon sits in the overflow, and
    /// opening the overflow takes activation from Noto before the click is
    /// delivered (measured): an in-front Noto is never in front when the click
    /// arrives, so the toggle's "hide" could not happen. A launch shows,
    /// restores or brings Noto forward and never hides it; a second select of
    /// a double click finds it shown and does nothing.
    /// </remarks>
    private void OnTrayInvoked(int receivedAt) => ActivateFromTray(receivedAt, "invoked");

    /// <summary>
    /// A launch from the icon, through the one coordinator — or, without one, the hotkey's fallback.
    /// <see cref="WorkspaceAction.Dropped"/> when it was dropped over an exclusive full-screen application (ADR-007,
    /// #287): a menu choice that does its work in the window then does nothing.
    /// </summary>
    private WorkspaceAction ActivateFromTray(int requestTime, string source)
    {
        if (_closing)
        {
            return WorkspaceAction.None;
        }

        WorkspaceAction action = WorkspaceAction.Focus;

        if (_coordinator is not null)
        {
            action = _coordinator.OnActivationRequested(WorkspaceRequest.Launch, requestTime);
        }
        else if (_windowHandle is not null)
        {
            _ = WindowActivation.BringToForeground(_windowHandle);
        }

        Trace.WriteLine($"Noto.Tray {source} action={action}");
        return action;
    }

    /// <summary>
    /// The icon's menu (parity A6). Where the workspace is, is read before the
    /// menu takes the foreground; what a choice does is decided again when it
    /// is made.
    /// </summary>
    private void OnTrayMenuRequested(TrayIcon tray, TrayMenuRequestedEventArgs request)
    {
        if (_closing || _windowHandle is null)
        {
            return;
        }

        TrayMenuState state = TrayMenu.For(WindowActivation.PresenceOf(_windowHandle));

        tray.ShowMenu(
            request,
            [
                new(TrayCommand.Show, "&Show Noto", state.ShowEnabled),
                new(TrayCommand.NoteFromClipboard, "New note from &clipboard", Enabled: true, SeparatorBefore: true),
                new(TrayCommand.Settings, "S&ettings…", Enabled: true),
                new(TrayCommand.Quit, "&Quit Noto", Enabled: true, SeparatorBefore: true),
            ],
            OnTrayCommand);
    }

    /// <summary>A menu choice, each through the path that already owns it.</summary>
    private void OnTrayCommand(TrayCommand command)
    {
        if (_closing)
        {
            return;
        }

        Trace.WriteLine($"Noto.Tray command={command}");

        switch (command)
        {
            case TrayCommand.Show:
                ActivateFromTray(Environment.TickCount, "show");
                break;

            case TrayCommand.NoteFromClipboard:
                // F18 (#157): shown as a launch would (never hidden), then a new note holding the clipboard, asking
                // which folder first when Settings says to (#243): the shortcut's own path.
                if (ActivateFromTray(Environment.TickCount, "clipboard note") != WorkspaceAction.Dropped)
                {
                    _main?.NewNoteFromGlobalShortcut(fromClipboard: true);
                }

                break;

            case TrayCommand.Settings:
                // Settings is a window of its own (#386): opened, or focused, and the drawer is not shown.
                OpenSettingsWindow();
                break;

            case TrayCommand.Quit:
                Quit();
                break;
        }
    }

    /// <summary>
    /// Start Noto with Windows set from Settings (Slice 1) or the welcome (#415): on or off, judged on what Windows has
    /// now, through one registration. Turned off in Windows' Startup apps stays as it is: Noto never changes that.
    /// </summary>
    /// <returns>What Windows has afterwards; <see langword="null"/> when there is no registration to change.</returns>
    private LoginStartupState? SetLoginStartup(bool on, string source)
    {
        if (_login is null)
        {
            return null;
        }

        LoginStartupState before = _login.State();
        LoginStartupState after = (before, on) switch
        {
            (LoginStartupState.Off, true) => _login.Enable(),
            (LoginStartupState.On, false) => _login.Disable(),
            _ => before,
        };

        Trace.WriteLine($"Noto.Login before={before} after={after} source={source}");
        return after;
    }

    /// <summary>The welcome's choice. A Settings window open beside the welcome shows what Windows has now.</summary>
    private LoginStartupState? SetLoginStartupFromWelcome(bool on)
    {
        LoginStartupState? after = SetLoginStartup(on, "welcome");
        _settingsWindow?.Page.Refresh();
        return after;
    }

    /// <summary>
    /// A stored preference changed (Slice 1): its owner applies it now. Every preference Settings writes has exactly
    /// one owner here; the width, which the dock writes for itself, has none.
    /// </summary>
    /// <remarks>
    /// The store raises the change on the thread that wrote it. Settings writes on the UI thread, which owns every
    /// owner below; a write from anywhere else is handed to it.
    /// </remarks>
    private void OnSettingChanged(SettingKey key, SqliteSettingsStore settings, WorkspacePreferences preferences)
    {
        if (_window is null || _closing)
        {
            return;
        }

        if (!_window.DispatcherQueue.HasThreadAccess)
        {
            _ = _window.DispatcherQueue.TryEnqueueGuarded(() => OnSettingChanged(key, settings, preferences));
            return;
        }

        if (key == SettingKeys.AppearanceTheme && _main is not null)
        {
            ApplyTheme(_main, preferences.Theme);
        }
        else if (key == SettingKeys.AppearanceThemeFile && _main is not null && _themes is not null)
        {
            _themes.Apply(preferences.ThemeFile, _main.Drawer);
        }
        else if (key == SettingKeys.EditorFormatToolbarPlacement)
        {
            NoteEditorHost.FormatToolbarPlacement = preferences.FormatToolbar;
        }
        else if (key == SettingKeys.EditorFileLinks && _main is not null)
        {
            _main.ApplyFileLinks(preferences.FileLinks);
        }
        else if (key == SettingKeys.EditorColorCopyFormat)
        {
            MarkdownReadView.ColorCopyFormat = preferences.ColorCopyFormat;
        }
        else if (key == SettingKeys.ImportingPicture)
        {
            NoteEditorHost.PictureDrops = preferences.PictureDrop;
        }
        else if (key == SettingKeys.ImportingTextFile)
        {
            NoteEditorHost.TextFileDrops = preferences.TextFileDrop;
        }
        else if (key == SettingKeys.ImportingRecycleFiles && _main is not null)
        {
            _main.RecyclesImportedFiles = preferences.RecycleImportedFiles;
        }
        else if (key == SettingKeys.EditorPasteCodeBlock)
        {
            NoteEditorHost.PastesCodeBlock = preferences.PasteCodeBlock;
        }
        else if (key == SettingKeys.EditorCheckedTasksToBottom)
        {
            NoteEditorHost.MovesCheckedTasks = preferences.CheckedTasksToBottom;
        }
        else if ((key == SettingKeys.ExportingPictureBackground || key == SettingKeys.ExportingPictureMargins || key == SettingKeys.ExportingPictureShape || key == SettingKeys.ExportingPictureFooter) && _main is not null)
        {
            _main.PictureExport = preferences.PictureExport;
        }
        else if (key == SettingKeys.BackupAutomatic || key == SettingKeys.BackupFrequency || key == SettingKeys.BackupFolder)
        {
            _ = CheckAutomaticBackup();
        }
        else if ((key == SettingKeys.AppearanceNoteFont || key == SettingKeys.AppearanceNoteSize) && _main is not null)
        {
            _main.ApplyNoteText(preferences.NoteFont, preferences.NoteSize);

            // Settings, if open, shows a size its shortcut changed.
            _settingsWindow?.Page.Refresh();
        }
        else if (key == SettingKeys.AppearanceLineHeight || key == SettingKeys.AppearanceParagraphSpacing)
        {
            NoteSpacing.Apply(preferences.LineHeight, preferences.ParagraphSpacing);
        }
        else if (key == SettingKeys.AppearanceNoteColorStyle && _main is not null)
        {
            _main.ApplyNoteColorStyle(preferences.NoteColorStyle);
        }
        else if (key == SettingKeys.AppearanceColorChips)
        {
            MarkdownReadView.ShowsColorChips = preferences.ColorChips;
        }
        else if (key == SettingKeys.AppearanceNewNoteColor && _main is not null)
        {
            _main.NewNoteColor = preferences.NewNoteColor;
        }
        else if (key == SettingKeys.WorkspaceEdge)
        {
            _coordinator?.ChangeEdge(DockEdges.From(preferences.Edge));
            ApplyEdgeReveal(preferences);
            ApplyOpenBar(preferences);
        }
        else if (key == SettingKeys.HotSideEnabled || key == SettingKeys.DragRevealEnabled)
        {
            ApplyEdgeReveal(preferences);
        }
        else if (key == SettingKeys.OpenBarMode || key == SettingKeys.OpenBarDrop)
        {
            ApplyOpenBar(preferences);
        }
        else if (key == SettingKeys.TrayIconEnabled)
        {
            ApplyTrayIcon(preferences);
        }
        else if (key == SettingKeys.WorkspaceEscape && _main is not null)
        {
            _main.Escape = preferences.Escape;
        }
        else if (key == SettingKeys.WorkspaceHideOnDeactivation && _coordinator is not null)
        {
            _coordinator.HideOnDeactivation = preferences.HideOnDeactivation;
        }
        else if (key == SettingKeys.WorkspaceDock && _coordinator is not null)
        {
            _coordinator.SetDockMode(preferences.Dock);
            _main?.SetDock(preferences.Dock);
        }
        else if (key == SettingKeys.WorkspaceSingleClickOpen && _main is not null)
        {
            _main.SingleClickOpen = preferences.SingleClickOpen;
        }
        else if (key == SettingKeys.WorkspaceCtrlEnterHides && _main is not null)
        {
            _main.CtrlEnterHides = preferences.CtrlEnterHides;
        }
        else if (key == SettingKeys.NotesNewMode && _main is not null)
        {
            _main.NewNoteMode = preferences.NewNoteMode;
        }
        else if (key == SettingKeys.NotesNewPlacement && _main is not null)
        {
            _main.NewNotePlacement = preferences.NewNotePlacement;
        }
        else if (key == SettingKeys.NotesAskFolder && _main is not null)
        {
            _main.AskFolder = preferences.AskFolder;
        }
        else if (key == SettingKeys.HotkeyEnabled)
        {
            ApplyHotkeyEnabled(settings, GlobalAction.ShowHide, preferences.HotkeyEnabled);
        }
        else if (key == SettingKeys.NewNoteHotkeyEnabled)
        {
            ApplyHotkeyEnabled(settings, GlobalAction.NewNote, preferences.NewNoteHotkeyEnabled);
        }
        else if (key == SettingKeys.ClipboardNoteHotkeyEnabled)
        {
            ApplyHotkeyEnabled(settings, GlobalAction.NoteFromClipboard, preferences.ClipboardNoteHotkeyEnabled);
        }
        else if (key == SettingKeys.SearchHotkeyEnabled)
        {
            ApplyHotkeyEnabled(settings, GlobalAction.Search, preferences.SearchHotkeyEnabled);
        }
        else if (key == SettingKeys.ChangeSideHotkeyEnabled)
        {
            ApplyHotkeyEnabled(settings, GlobalAction.ChangeSide, preferences.ChangeSideHotkeyEnabled);
        }
        else if (key == SettingKeys.KeepOpenHotkeyEnabled)
        {
            ApplyHotkeyEnabled(settings, GlobalAction.KeepOpen, preferences.KeepOpenHotkeyEnabled);
        }
        else
        {
            return;
        }

        // The key, never a value a user typed: evidence for the settings harness.
        Trace.WriteLine($"Noto.Settings applied key={key.Name}");
    }

    /// <summary>
    /// Hot Side and drag to reveal (#185, ADR-007 §9), applied at once: the hook is installed while either is on and
    /// removed when both are off, and told what is on and where the docked edge is now. Called at launch, when either
    /// setting or the side changes, and whenever Noto is hidden.
    /// </summary>
    private void ApplyEdgeReveal(WorkspacePreferences preferences)
    {
        bool hotSide = preferences.HotSide;
        bool drag = preferences.DragReveal;

        if ((!hotSide && !drag) || _window is null || _windowHandle is null || _docked is null || _coordinator is null)
        {
            _edgePointer?.Dispose();
            _edgePointer = null;
            return;
        }

        if (_edgePointer is null)
        {
            // The hook decides on its own thread; the reveal is carried out here, on the UI thread.
            DispatcherQueue ui = _window.DispatcherQueue;
            _edgePointer = EdgePointer.Start(_windowHandle, requestTime => _ = ui.TryEnqueueGuarded(() => RevealAtEdge(requestTime)));
        }

        _edgePointer?.Configure(hotSide, drag, _docked.Edge);
    }

    /// <summary>
    /// A gesture at the docked edge revealed Noto (#185): through the one activation path, as a launch, which shows,
    /// restores or brings Noto forward and never hides it, with every drop the coordinator applies.
    /// </summary>
    private void RevealAtEdge(int requestTime)
    {
        if (_closing || _coordinator is null)
        {
            return;
        }

        WorkspaceAction action = _coordinator.OnActivationRequested(WorkspaceRequest.Launch, requestTime);
        Trace.WriteLine($"Noto.Edge reveal action={action}");
    }

    /// <summary>
    /// The Open Bar (#185 part 2, ADR-007 §10), applied at once: the window exists only while the setting is on, and is
    /// told what is on, the side, and whether Noto is hidden (a minimized Noto counts: a launch restores it). Called at
    /// launch, when either setting or the side changes, and whenever Noto is shown or hidden.
    /// </summary>
    private void ApplyOpenBar(WorkspacePreferences preferences)
    {
        OpenBarMode mode = preferences.OpenBar;

        if (mode == OpenBarMode.Off || _windowHandle is null || _docked is null || _coordinator is null)
        {
            _openBar?.Dispose();
            _openBar = null;
            return;
        }

        if (_openBar is null)
        {
            try
            {
                _openBar = OpenBarWindow.Create(_windowHandle, OpenFromBar);
            }
            catch (Win32Exception ex)
            {
                // No bar: the other ways to Noto are unaffected, and the next change of the setting tries again.
                Trace.WriteLine($"Noto.OpenBar created=False error={ex.NativeErrorCode}");
                return;
            }
        }

        // A shown Settings window counts as Noto shown (#386, D6): the bar is not there while it is on screen; a hidden one does not count.
        bool hidden = _settingsWindow is not { IsShown: true } && WindowActivation.PresenceOf(_windowHandle) is WorkspacePresence.Hidden or WorkspacePresence.Minimized;
        _openBar.Configure(mode, preferences.OpenBarDrop, _docked.Edge, hidden);
    }

    /// <summary>
    /// The Open Bar was clicked, or files were dropped on it (#185; parity A3, J27): Noto is shown through the one
    /// activation path, as a launch, as the hotkey, the tray and Hot Side show it; the files then go where a drop on
    /// Noto would (<see cref="MainWindow.ImportDroppedOnBar"/>).
    /// </summary>
    private void OpenFromBar(int requestTime, IReadOnlyList<string> files)
    {
        if (_closing || _coordinator is null)
        {
            return;
        }

        WorkspaceAction action = _coordinator.OnActivationRequested(WorkspaceRequest.Launch, requestTime);
        Trace.WriteLine($"Noto.OpenBar launch action={action}");

        if (files.Count > 0 && action != WorkspaceAction.Dropped)
        {
            _main?.ImportDroppedOnBar(files);
        }
    }

    /// <summary>
    /// The workspace's theme (Slice 1, parity J21), set on the drawer: every brush is declared per theme (ADR-011), so
    /// the whole drawer, popups included, follows it. High contrast, when on, overrides all three.
    /// </summary>
    /// <remarks>
    /// The window's content is pinned Dark under a see-through window (F2), so "System" cannot be inherited: it is
    /// Windows' own app mode, read here and followed live (<see cref="SystemColors"/>).
    /// </remarks>
    private void ApplyTheme(MainWindow window, WorkspaceTheme theme)
    {
        FrameworkElement drawer = window.Drawer;
        ElementTheme element = ThemeFor(theme);

        drawer.RequestedTheme = element;

        // The Settings window (#386) follows the same theme, on its own solid root; the see-through trick is the drawer's.
        _settingsWindow?.ApplyTheme(element);

        // A theme's note colour names are its light or dark ones, as the drawer is (#269).
        NotePalette.Dark = drawer.ActualTheme == ElementTheme.Dark;

        Trace.WriteLine($"Noto.Settings theme={theme} actual={drawer.ActualTheme}");
    }

    /// <summary>The element theme a stored theme means: "System" is Windows' own app mode, read now.</summary>
    private static ElementTheme ThemeFor(WorkspaceTheme theme) => theme switch
    {
        WorkspaceTheme.Light => ElementTheme.Light,
        WorkspaceTheme.Dark => ElementTheme.Dark,
        _ => SystemIsDark() ? ElementTheme.Dark : ElementTheme.Light,
    };

    /// <summary>Windows' app mode, as Windows documents reading it: a black background colour is dark mode.</summary>
    private static bool SystemIsDark() => SystemColors.GetColorValue(UIColorType.Background) is { R: 0, G: 0, B: 0 };

    /// <summary>
    /// The show/hide hotkey turned on or off in Settings (Slice 1): registered or released now, through the same
    /// start-up path. A chord that cannot be registered is reported in Settings; the stored choice stays the user's.
    /// </summary>
    private void ApplyHotkeyEnabled(SqliteSettingsStore settings, GlobalAction action, bool enabled)
    {
        string? refusal = null;

        if (!enabled)
        {
            HotkeyOf(action)?.Dispose();
            SetHotkeyOf(action, null);
        }
        else if (HotkeyOf(action) is null)
        {
            SetHotkeyOf(action, StartHotkey(settings, action, out refusal));
        }

        ShowHotkeyMessage(action, refusal);
        Trace.WriteLine($"Noto.Hotkey enabled={enabled} registered={HotkeyOf(action)?.IsRegistered ?? false} action={action}");
    }

    /// <summary>
    /// Quit: the close Alt+F4 makes, through <c>AppWindow.Closing</c> — one
    /// save, a failure cancels, a second close with the same text discards.
    /// </summary>
    /// <remarks>
    /// <c>WM_CLOSE</c> is sent, so Closing — and Closed, if the close went ahead
    /// — have run when it returns (measured). A close a failed save cancelled
    /// leaves Noto open: it is then shown as a launch would, so its notice can
    /// be read even if Noto was minimized. A hidden Noto is never unsaved:
    /// every hide saves first.
    /// </remarks>
    /// <summary>
    /// The one shutdown transition (ADR-014), entered once: from a close that
    /// goes ahead, or from the failure path (#10). From here a later launch is
    /// told Noto is shutting down, and waits to take over instead of handing
    /// its request to a closing window.
    /// </summary>
    private void BeginShutdownOnce()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _settingsWindow?.MarkEnding();
        _activationPipe?.BeginShutdown();
        _coordinator?.BeginShutdown();
        Trace.WriteLine($"Noto.Instance shutting-down key={_instanceKey?.PathHash}");
    }

    /// <summary>
    /// Quits, and starts Noto again on the same data root once everything is released (a restore applies at that
    /// start, ADR-020 §3). The one end of the application stays the window's Closed; the new process starts at the end
    /// of <see cref="ReleaseResources"/>, after the data root's claim is let go.
    /// </summary>
    /// <returns>
    /// Whether Noto is ending. When the close was cancelled, because a note could not be saved, a later close is only a
    /// close (#399).
    /// </returns>
    private bool Restart()
    {
        _restartAfterRelease = true;
        Quit();

        if (!_closing)
        {
            _restartAfterRelease = false;
        }

        return _closing;
    }

    /// <summary>
    /// What the process holds, released when it ends: when the window is
    /// destroyed, or on the failure and startup-failure paths. Every disposal
    /// is idempotent.
    /// </summary>
    private void ReleaseResources()
    {
        // Settings goes first (#386): really closed, not hidden, and a recorder still listening gives its chord back. On the UI
        // thread only; a failure path that runs elsewhere ends the process, which ends the window.
        if (_settingsWindow is { } settings && settings.DispatcherQueue.HasThreadAccess)
        {
            _settingsWindow = null;

            try
            {
                settings.End();
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                Debug.WriteLine($"Closing the Settings window failed: {ex.GetType().Name}");
            }
        }

        // The icon first: before the mutex is released, so a successor's
        // icon never appears beside this one.
        _tray?.Dispose();
        _hotkey?.Dispose();
        _newNoteHotkey?.Dispose();
        _clipboardNoteHotkey?.Dispose();
        _searchHotkey?.Dispose();
        _changeSideHotkey?.Dispose();
        _keepOpenHotkey?.Dispose();
        _edgePointer?.Dispose();
        _openBar?.Dispose();

        // #203: Dock's strip goes back before the process ends, the mutex goes and a successor starts. A crash needs no
        // code: the shell gives the space back (docs/research/dock-appbar-spike.md).
        _docked?.ReleaseReservation();

        // Every save has run: close the database file before the mutex goes, so a successor never meets this
        // process's handle and the process never ends holding it.
        _database?.Release();

        // The pipe first, then the mutex: a successor waiting on the
        // mutex must find the pipe's name free when it gets it.
        Trace.WriteLine($"Noto.Instance released key={_instanceKey?.PathHash}");
        _activationPipe?.Dispose();
        _ownership?.Dispose();

        // A restart (a restore committed): only the data root is passed on, so it is the same workspace, shown.
        if (_restartAfterRelease)
        {
            _restartAfterRelease = false;
            Trace.WriteLine("Noto.Portability restarting");
            _ = Relaunch.Start(Environment.GetCommandLineArgs().Where(a => a.StartsWith(DataRootSwitch, StringComparison.Ordinal)));
        }
    }

    /// <summary>
    /// #10: the editor's own save, once, after a failure. On the UI thread it
    /// runs directly; from another thread it is handed to the UI thread and
    /// waited on for a bounded time, so a UI thread that is itself stuck
    /// cannot hold the process open.
    /// </summary>
    private bool SaveOnFailure()
    {
        if (_main is not { } main || _window?.DispatcherQueue is not { } ui)
        {
            return true;
        }

        if (ui.HasThreadAccess)
        {
            return main.SaveBeforeHide();
        }

        bool saved = false;
        using var done = new ManualResetEventSlim();

        bool queued = ui.TryEnqueueGuarded(() =>
        {
            try
            {
                saved = main.SaveBeforeHide();
            }
            finally
            {
                done.Set();
            }
        });

        return queued && done.Wait(FailureSaveTimeout) && saved;
    }

    /// <summary>
    /// #10: the end after a failure: the one shutdown transition, the same
    /// release the window's Closed runs, then the exit code that says why.
    /// </summary>
    private void ExitAfterFailure()
    {
        // F16 (#10): when, and how soon after its start, for the next start to tell a crash loop. Times only.
        if (_failuresFile is { } failures)
        {
            FailureHistory.Append(failures, new Failure(TimeProvider.System.GetUtcNow(), _sinceStart.Elapsed));
        }

        try
        {
            BeginShutdownOnce();
            ReleaseResources();
        }
        finally
        {
            // The exit is unconditional: a release that throws must not leave a failed process running.
            Environment.Exit(FailedExitCode);
        }
    }

#if DEBUG
    private static DispatcherTimer? _faultTimer;

    /// <summary>
    /// Debug builds only. A file named <c>noto-fault-ui</c> or
    /// <c>noto-fault-thread</c> in the data root throws on the UI thread or on
    /// another thread, once; the file is deleted first. Not compiled into
    /// Release.
    /// </summary>
    private static void ArmFaultInjection(DispatcherQueue ui, string dataRoot)
    {
        // A XAML timer, so a fault thrown in its Tick is a XAML callback's (Application.UnhandledException). Held
        // in a field: a timer only a local refers to can be collected and stop ticking.
        var timer = _faultTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) =>
        {
            string onThread = Path.Join(dataRoot, "noto-fault-thread");
            string onQueue = Path.Join(dataRoot, "noto-fault-queue");
            string onUi = Path.Join(dataRoot, "noto-fault-ui");

            if (File.Exists(onThread))
            {
                File.Delete(onThread);
                new Thread(() => throw new InvalidOperationException("Injected fault on another thread (debug build).")) { IsBackground = true }.Start();
            }

            if (File.Exists(onQueue))
            {
                File.Delete(onQueue);
                _ = ui.TryEnqueueGuarded(() => throw new InvalidOperationException("Injected fault in a queued callback (debug build)."));
            }

            if (File.Exists(onUi))
            {
                File.Delete(onUi);
                throw new InvalidOperationException("Injected fault on the UI thread (debug build).");
            }
        };
        timer.Start();
    }
#endif

    private void Quit()
    {
        if (_windowHandle is null)
        {
            return;
        }

        WindowClose.Request(_windowHandle);

        if (!_closing)
        {
            ActivateFromTray(Environment.TickCount, "quit-cancelled");
        }
    }

    /// <summary>
    /// Windows asks whether the session may end (ADR-014): unsaved text is
    /// saved now, synchronously. A failure refuses a non-critical end, with a
    /// reason Windows shows; nothing is discarded silently.
    /// </summary>
    /// <remarks>
    /// Nothing changes state here: the session's end may still be cancelled.
    /// </remarks>
    private void OnSessionEnding(SessionEndingEventArgs e)
    {
        bool saved = _main?.SaveBeforeHide() ?? true;
        Trace.WriteLine($"Noto.Session query critical={e.Critical} saved={saved}");

        if (!saved && _windowHandle is not null)
        {
            e.Block(_windowHandle, "Noto could not save a note. Cancel to keep it.");
        }
    }

    /// <summary>
    /// The session ends after all: a last synchronous save — for text typed
    /// after the query was answered — then the one close path. Shutdown begins
    /// only in <c>AppWindow.Closing</c>; a later or duplicate close request
    /// (Restart Manager sends its own) finds the window gone and does nothing.
    /// </summary>
    private void OnSessionEnded(bool ending)
    {
        Trace.WriteLine($"Noto.Session ended ending={ending}");

        if (!ending || _closing || _windowHandle is null)
        {
            return;
        }

        bool saved = _main?.SaveBeforeHide() ?? true;
        Trace.WriteLine($"Noto.Session saved={saved}");
        WindowClose.Post(_windowHandle);
    }

    /// <summary>
    /// <c>Ctrl+W</c>, or Escape where its behaviour hides (#16 slice 6):
    /// a dismissal, through the coordinator, which saves unsaved text first.
    /// Without a coordinator (docking failed) nothing hides — as the hotkey
    /// never hides there either.
    /// </summary>
    private void OnDismissRequested() =>
        _ = _coordinator?.OnActivationRequested(WorkspaceRequest.Dismiss, Environment.TickCount);

    /// <summary>
    /// Activation crossed Noto's process boundary (#16 slice 6; parity A13,
    /// "close on outside click").
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Activation loss, not a click.</b> Parity's "outside click" is
    /// implemented as <c>WM_ACTIVATEAPP</c>: activation moving to another
    /// application — by a click, Alt+Tab, a newly launched window, the Start
    /// menu or a virtual-desktop switch. Windows never sends it for a move to
    /// one of Noto's own windows (a context menu, an IME window).
    /// </para>
    /// <para>
    /// <b>Recorded now, decided later</b> (ADR-007 §4, "The activation
    /// generation"): each change is posted, not carried out inside the
    /// activation change, and carries the generation it was made in. A later
    /// change, or Noto bringing itself forward, before it is decided makes it
    /// stale.
    /// </para>
    /// <para>
    /// <b>Never hidden and in the foreground.</b> An activation that landed —
    /// Noto already the foreground window at the message, as the event
    /// observed it then — shows a hidden workspace, as a launch would. One that
    /// did not land (another process's refused foreground request) changes
    /// nothing.
    /// </para>
    /// </remarks>
    private void OnAppActivationChanged(AppActivationEventArgs change)
    {
        if (_coordinator is null || _window is null)
        {
            return;
        }

        int changedAt = Environment.TickCount;

        if (change.Active)
        {
            int returned = _coordinator.OnAppActivated();
            bool landed = change.Landed;

            _ = _window.DispatcherQueue.TryEnqueueGuarded(() =>
            {
                if (_closing || _coordinator is null)
                {
                    return;
                }

                _ = _coordinator.OnActivationReturned(returned, landed, changedAt);
            });

            return;
        }

        int generation = _coordinator.OnAppDeactivated();

        _ = _window.DispatcherQueue.TryEnqueueGuarded(() =>
        {
            if (_closing || _coordinator is null)
            {
                return;
            }

            _ = _coordinator.OnDeactivationRequested(generation, changedAt);
        });
    }

    /// <summary>
    /// Docks the window to its remembered edge at its remembered width, and
    /// keeps it docked while the user resizes it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The order is the one the #16 slice 3 spike validated: chrome, then the
    /// dock's window subclass, then the first move — which runs through
    /// <see cref="DockedWindow.MoveOwn"/>, so the position guard that refuses
    /// every other reposition lets it through.
    /// </para>
    /// <para>
    /// <b>Chrome.</b> No title bar, no minimise, no maximise. A WinUI 3
    /// caption drag never reaches the window's hit test, so a title bar would
    /// let the user drag the window off its edge. Closing it is Alt+F4, the
    /// taskbar menu or the tray's Quit (#16 slice 7).
    /// </para>
    /// <para>
    /// The geometry and the resize behaviour are the platform's; the width
    /// chain is <see cref="WorkspacePreferences"/>'s. This method only
    /// obtains the handle, sets the presenter and makes the move.
    /// <c>AppWindow.MoveAndResize</c> takes outer coordinates (ADR-007 §4),
    /// so the rectangle is passed through unchanged.
    /// </para>
    /// <para>
    /// A failure leaves the window usable where Windows opened it: if the
    /// dock cannot be installed, the chrome is put back. Only the failures
    /// the platform documents are caught.
    /// </para>
    /// </remarks>
    private void DockAtLaunch(Window window, WorkspacePreferences preferences)
    {
        OverlappedPresenter? presenter = window.AppWindow.Presenter as OverlappedPresenter;

        try
        {
            var handle = WindowHandle.FromHwnd(WindowNative.GetWindowHandle(window));
            DockEdge edge = DockEdges.From(preferences.Edge);

            SetDockedChrome(presenter, docked: true);

            _docked = DockedWindow.Attach(handle, edge);
            _docked.Resized += (_, e) =>
            {
                if (!preferences.RememberWidth(e.Monitor.Value, e.VisibleWidthDip))
                {
                    // The width on screen stays what the user chose; only
                    // remembering it failed.
                    Debug.WriteLine("The workspace width could not be saved.");
                }
            };

            double widthDip = preferences.WidthFor(DisplayMonitors.ForWindow(handle).Id.Value);
            PixelRect outer = WindowDocking.OuterBoundsFor(handle, edge, widthDip);

            // The requested width, not the clamped one: what a restore re-docks at.
            _docked.Remember(widthDip);

            _docked.MoveOwn(() => window.AppWindow.MoveAndResize(new RectInt32(outer.Left, outer.Top, outer.Width, outer.Height)));
            KeepInnerEdge((MainWindow)window, _docked);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or COMException)
        {
            if (_docked is null)
            {
                SetDockedChrome(presenter, docked: false);
            }

            Debug.WriteLine($"Docking failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// The drawer's inner edge (F2, #145): its shape (<see cref="MainWindow.ShapeDrawer"/>) and its resize grip. The
    /// docked window has no frame, so the edge it resizes from is a non-client region inside the drawer
    /// (<see cref="DockGeometry.ResizeGrip"/>), which the dock's hit test keeps. Placed now and again whenever the
    /// window's size or place changes: a resize, a DPI change, a change of side.
    /// </summary>
    private static void KeepInnerEdge(MainWindow window, DockedWindow docked)
    {
        InputNonClientPointerSource source = InputNonClientPointerSource.GetForWindowId(window.AppWindow.Id);

        void Place()
        {
            window.ShapeDrawer(docked.Edge);
            SizeInt32 size = window.AppWindow.Size;
            double scale = window.Content?.XamlRoot?.RasterizationScale ?? 1.0;
            PixelRect grip = DockGeometry.ResizeGrip(docked.Edge, size.Width, size.Height, scale);

            // A floating card (D10) is inset from the window on every side, so the grip is on the card, not in the
            // transparent room around it: moved in by the inset, and shortened by it at the top and the bottom.
            // Docked, the inset is nothing and the grip is where it was.
            int inset = (int)Math.Round(window.DrawerInset * scale);
            int across = docked.Edge == DockEdge.Right ? inset : -inset;
            source.ClearRegionRects(NonClientRegionKind.LeftBorder);
            source.ClearRegionRects(NonClientRegionKind.RightBorder);
            source.SetRegionRects(
                docked.Edge == DockEdge.Right ? NonClientRegionKind.LeftBorder : NonClientRegionKind.RightBorder,
                [new RectInt32(grip.Left + across, grip.Top + inset, grip.Width, grip.Height - (2 * inset))]);
        }

        Place();
        window.DrawerShapeChanged += (_, _) => Place();
        window.AppWindow.Changed += (_, e) =>
        {
            if (e.DidSizeChange || e.DidPositionChange)
            {
                Place();
            }
        };
    }

    /// <summary>
    /// A start's first show (F2, #145): the window is kept off the screen (cloaked) from the moment it is activated until
    /// the drawer has been laid out and drawn once just past its edge, then put on the screen and slid in, as a show by
    /// the hotkey is. Without it, the window showed black, with a frame line, for about half a second before anything
    /// was drawn (the owner's recording, 2026-11-10).
    /// </summary>
    /// <remarks>
    /// Never left off the screen: whatever happens, the window is put back after <see cref="PresentDeadline"/>. A
    /// start that docking failed for has no edge to slide from, so it is shown in place once drawn.
    /// </remarks>
    private void PresentWhenDrawn(MainWindow main)
    {
        WindowHandle handle = _windowHandle!;

        try
        {
            WindowTransparency.Cloak(handle, cloaked: true);
        }
        catch (COMException ex)
        {
            Trace.WriteLine($"Noto.Workspace present cloak-failed error=0x{ex.HResult:X8}");
            return;
        }

        bool placed = false;
        bool presented = false;
        DispatcherQueueTimer deadline = main.DispatcherQueue.CreateTimer();

        void Present(string reason)
        {
            if (presented)
            {
                return;
            }

            presented = true;
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnRendering;
            deadline.Stop();

            try
            {
                WindowTransparency.Cloak(handle, cloaked: false);
            }
            catch (COMException ex)
            {
                Trace.WriteLine($"Noto.Workspace present uncloak-failed error=0x{ex.HResult:X8}");
            }

            if (placed && _docked is { } docked)
            {
                main.Motion.Enter(docked.Edge, fromCurrent: false);
            }

            Trace.WriteLine($"Noto.Workspace presented reason={reason}");
        }

        // Raised before each frame is drawn: the first with the drawer laid out places it past its edge, so the frame
        // drawn next has it there; the one after puts the window on the screen and starts the slide.
        void OnRendering(object? sender, object e)
        {
            if (main.Drawer.ActualWidth <= 0)
            {
                return;
            }

            if (!placed && _docked is { } docked)
            {
                main.Motion.PrepareEnter(docked.Edge);
                placed = true;
                return;
            }

            Present("drawn");
        }

        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnRendering;
        deadline.Interval = PresentDeadline;
        deadline.IsRepeating = false;
        deadline.Tick += (_, _) => Present("deadline");
        deadline.Start();
    }

    /// <summary>
    /// Checks for an automatic backup (F15): set once the data's owners exist. Returns how long to wait before the next.
    /// </summary>
    private Func<Task<TimeSpan>>? _automaticBackup;

    /// <summary>Checks for an automatic backup on a timer; kept so it is not collected.</summary>
    private DispatcherQueueTimer? _backupTimer;

    /// <summary>How long after a start the first automatic-backup check runs: off the start's path.</summary>
    private static readonly TimeSpan FirstBackupCheck = TimeSpan.FromSeconds(30);

    private void ScheduleAutomaticBackups(DispatcherQueue queue)
    {
        _backupTimer = queue.CreateTimer();
        _backupTimer.Interval = FirstBackupCheck;
        _backupTimer.IsRepeating = true;
        _backupTimer.Tick += async (_, _) => await CheckAutomaticBackup();
        _backupTimer.Start();
    }

    /// <summary>
    /// Checks for an automatic backup now, on the timer or because Back up automatically, its frequency (#199) or its
    /// folder (#233) changed, then sets the timer for when the next is due: a change applies at once, without a restart.
    /// </summary>
    private async Task CheckAutomaticBackup()
    {
        if (_automaticBackup is not { } check || _backupTimer is not { } timer)
        {
            return;
        }

        // Stopped while it checks, then restarted, so the wait counts from now: a new interval set on a running timer
        // took effect only after one more tick at the old one (measured, F22: a second check 30 s after the first).
        timer.Stop();
        timer.Interval = await check();
        timer.Start();

        // A backup reads the whole database: what it touched is given back if Noto is hidden (F22).
        TrimWhenHidden();
    }

    /// <summary>How long Noto stays hidden before it gives back the memory it is not using (F22, #160).</summary>
    private static readonly TimeSpan TrimDelay = TimeSpan.FromSeconds(5);

    private DispatcherQueueTimer? _trimTimer;

    /// <summary>
    /// Once Noto has been hidden for <see cref="TrimDelay"/>, Windows takes back the physical memory it is not using
    /// (F22, #160; <see cref="ProcessMemory"/>): after a hide, a hidden start at sign-in, and a backup check. Shown again
    /// meanwhile, nothing is done; the pages a show needs come back as it touches them.
    /// </summary>
    private void TrimWhenHidden()
    {
        if (_window is null)
        {
            return;
        }

        if (_trimTimer is null)
        {
            _trimTimer = _window.DispatcherQueue.CreateTimer();
            _trimTimer.IsRepeating = false;
            _trimTimer.Interval = TrimDelay;
            _trimTimer.Tick += (_, _) =>
            {
                if (!_closing && _windowHandle is not null && _settingsWindow is not { IsShown: true } && WindowActivation.PresenceOf(_windowHandle) == WorkspacePresence.Hidden)
                {
                    Trace.WriteLine($"Noto.Memory trimmed accepted={ProcessMemory.Trim()}");
                }
            };
        }

        _trimTimer.Stop();
        _trimTimer.Start();
    }

    /// <summary>
    /// An automatic backup, if it is on and one is due at the chosen frequency (F15, #15; #199), into the chosen folder or
    /// the data folder's backups (#233). A failure is traced and tried again an interval later, an hour at most, as if one
    /// had been taken; it never interrupts the user.
    /// </summary>
    /// <returns>How long to wait before the next check: an hour while automatic backup is off.</returns>
    private static async Task<TimeSpan> BackupIfDue(DataPortability portability, WorkspacePreferences preferences)
    {
        // Each check says how it ended (F22: the idle measurement starts once the first one has).
        if (!preferences.AutomaticBackups)
        {
            Trace.WriteLine("Noto.Backup automatic off");
            return AutomaticBackups.LongestWait;
        }

        BackupFrequency frequency = preferences.BackupFrequency;
        DateTimeOffset? newest;

        try
        {
            string folder = preferences.BackupFolder;
            bool written = await portability.BackupIfDue(frequency, folder);

            // A chosen folder that was gone or refused it (#233) is said apart: the backup is in the data folder instead.
            Trace.WriteLine(!written ? "Noto.Backup automatic not-due"
                : portability.UnavailableBackupFolder is null ? "Noto.Backup automatic written"
                : "Noto.Backup automatic written fell-back=default");
            newest = portability.NewestAutomaticBackup;
        }
        catch (Exception ex) when (ex is PortabilityException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            Trace.WriteLine($"Noto.Backup automatic failed error={ex.GetType().Name}");
            newest = TimeProvider.System.GetLocalNow();
        }

        return AutomaticBackups.UntilNextCheck(newest, TimeProvider.System.GetLocalNow(), frequency);
    }

    /// <summary>How long a start may stay off the screen while it is drawn, at most (<see cref="PresentWhenDrawn"/>).</summary>
    private static readonly TimeSpan PresentDeadline = TimeSpan.FromSeconds(1);

    private static void SetDockedChrome(OverlappedPresenter? presenter, bool docked)
    {
        if (presenter is null)
        {
            return;
        }

        presenter.SetBorderAndTitleBar(!docked, !docked);
        presenter.IsMaximizable = !docked;
        presenter.IsMinimizable = !docked;
    }
}
