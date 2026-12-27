using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Activation;
using Noto.Platform.Windows;
using Windows.Graphics;
using Windows.System;
using WinRT.Interop;

namespace Noto;

/// <summary>
/// Settings in its own window (#386, ADR-007 "The Settings window"): a normal, resizable window around
/// <see cref="SettingsPage"/>, created by <c>App</c> when Settings is first opened, once, and hidden (not destroyed) when it is closed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Normal chrome.</b> Windows' own frame, buttons, dragging and snapping, a solid background, no backdrop, no docking: none of the
/// drawer's frame code applies. The page draws what is behind the buttons (the redesign, phase 6), so the caption is the page's own
/// surfaces in every theme. The title is not exactly "Noto" (the harness picks the drawer by that title).
/// </para>
/// <para>
/// <b>Closing it hides it</b> (D3, changed by the owner after the first build, which rebuilt it on every open): the X and
/// Escape cancel the close, give a listening recorder its chord back, and hide the window, so the instance, its page and
/// its size are kept. Only <see cref="End"/>, at shutdown, session end, restart and Quit, really closes it. Closing it never
/// ends the application: only the drawer's <c>Closed</c> does (ADR-014).
/// </para>
/// </remarks>
public sealed partial class SettingsWindow : Window
{
    // The wanted size and the smallest one, in DIP (decision D5): the placement fits them to the display.
    private const double DefaultWidthDip = 760;
    private const double DefaultHeightDip = 600;

    // The size the user left it at, kept with the instance (D5): in memory, never stored, gone when Noto ends.
    private (double Width, double Height)? _size;

    // The application is ending: the next close is a real one, not a hide.
    private volatile bool _ending;

    // The drawer is topmost while shown; where this window cannot be placed clear of it, it is raised while active (D4).
    private bool _raiseWhileActive;

    internal SettingsWindow(SettingsContext context, IReadOnlyDictionary<GlobalAction, string?> hotkeyMessages)
    {
        InitializeComponent();

        Handle = WindowHandle.FromHwnd(WindowNative.GetWindowHandle(this));
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(SettingsContent.Caption);
        SettingsContent.Show(context, hotkeyMessages);
        SettingsContent.KeyDown += OnKeyDown;

        // #95: the same icon as the drawer, in this window's title bar and the taskbar and Alt+Tab entries.
        string icon = Path.Join(AppContext.BaseDirectory, "Assets", "Noto.ico");

        if (File.Exists(icon))
        {
            AppWindow.SetIcon(icon);
        }

        AppWindow.Closing += OnClosing;
        Activated += OnActivated;

        // The caption is DWM's, drawn from Windows' app mode: it follows the page's theme once the page has resolved it
        // (the first load and every theme change, a high-contrast switch included).
        SettingsContent.Loaded += (_, _) => SyncCaption();
        SettingsContent.ActualThemeChanged += (_, _) => SyncCaption();
    }

    /// <summary>The window, for the platform layer: its presence, and the recorder's owner.</summary>
    internal WindowHandle Handle { get; }

    /// <summary>The settings, for the application to hear what they ask for (an import, the tour).</summary>
    internal SettingsPage Page => SettingsContent;

    /// <summary>The window's smallest size, in DIP.</summary>
    internal static (double Width, double Height) MinimumDip => (400, 360);

    /// <summary>The size the window is wanted at, in DIP: the one the user left it at, else the default.</summary>
    internal (double Width, double Height) WantedDip => _size ?? (DefaultWidthDip, DefaultHeightDip);

    /// <summary>Whether the window is on screen. A hidden one is not Noto shown, in front, or anything else to the application (D6).</summary>
    internal bool IsShown => AppWindow.IsVisible;

    /// <summary>The user closed the window, which is about to be hidden and still in front if it was: the application says what is in front next.</summary>
    internal event EventHandler? Hiding;

    /// <summary>The user closed the window and it was hidden, not destroyed; the application stops counting it as shown.</summary>
    internal event EventHandler? Hidden;

    /// <summary>The application is ending: from now the window really closes. Safe from any thread.</summary>
    internal void MarkEnding() => _ending = true;

    /// <summary>Really closes the window, at shutdown, session end, restart and Quit. UI thread only.</summary>
    internal void End()
    {
        _ending = true;
        Close();
    }

    /// <summary>Shows the hidden (or minimized) window in front, on the page it was left on, and focuses the page list.</summary>
    internal void Reveal()
    {
        AppWindow.Show();
        SyncCaption();
        _ = WindowActivation.BringToForeground(Handle);
        Activate();
        FocusPages();
    }

    /// <summary>The user's theme, on the page: a solid, token background in it, and the dialogs it opens follow it.</summary>
    internal void ApplyTheme(ElementTheme theme)
    {
        SettingsContent.RequestedTheme = theme;
        SyncCaption();
    }

    /// <summary>The caption in the page's own surface, light or dark as the page is; Windows' own colours in high contrast.</summary>
    private void SyncCaption()
    {
        bool highContrast = new global::Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;

        if (SettingsContent.SurfaceColor is { } surface)
        {
            WindowChrome.Apply(Handle, SettingsContent.ActualTheme == ElementTheme.Dark, highContrast, surface);
        }

        // The buttons stand on the page's own surfaces, in its mode; in high contrast they are Windows'.
        AppWindow.TitleBar.PreferredTheme = highContrast ? TitleBarTheme.UseDefaultAppMode
            : SettingsContent.ActualTheme == ElementTheme.Dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        AppWindow.TitleBar.ButtonBackgroundColor = highContrast ? null : Microsoft.UI.Colors.Transparent;
        AppWindow.TitleBar.ButtonInactiveBackgroundColor = highContrast ? null : Microsoft.UI.Colors.Transparent;
    }

    /// <summary>Puts the window where the placement says, at no smaller than the minimum.</summary>
    internal void Place(SettingsWindowPlace place, int minWidthPx, int minHeightPx)
    {
        _raiseWhileActive = place.RaiseWhileActive;

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = minWidthPx;
            presenter.PreferredMinimumHeight = minHeightPx;
        }

        PixelRect outer = place.Outer;
        AppWindow.MoveAndResize(new RectInt32(outer.Left, outer.Top, outer.Width, outer.Height));
    }

    /// <summary>Focuses the page list's selected entry, once the window is laid out.</summary>
    internal void FocusPages() =>
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, SettingsContent.FocusFirst);

    /// <summary>Escape closes the window; a listening recorder takes it first and cancels the recording.</summary>
    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
        {
            return;
        }

        e.Handled = true;

        if (SettingsContent.IsRecording)
        {
            SettingsContent.CancelRecording();
            return;
        }

        // Not Close(): called by the application it destroys the window without raising AppWindow.Closing, and the kept
        // instance (D3) could never be shown again.
        HideKept();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs e)
    {
        bool active = e.WindowActivationState != WindowActivationState.Deactivated;

        // The bars of both windows show while either is in front (#335). Windows deactivates the old window first, so the last
        // of the two events a switch between them raises says "active".
        ScrollBars.SetWindowActive(active);

        // The recorder never listens while Noto is not in front: losing activation cancels it (Slice 1).
        if (!active)
        {
            SettingsContent.CancelRecording();
        }

        if (_raiseWhileActive && AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = active;
        }
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs e)
    {
        // A recorder still listening gives the chord back before the window goes or is hidden.
        SettingsContent.CancelRecording();

        if (_ending)
        {
            return;
        }

        // Hidden, not destroyed (D3): the instance, its page and its size stay.
        e.Cancel = true;
        HideKept();
    }

    /// <summary>What closing does, by the title bar or by Escape: the window goes from the screen and is kept for the next open.</summary>
    private void HideKept()
    {
        // The size is remembered now, since the window may have been moved or sized.
        try
        {
            double scale = DisplayMonitors.ForWindow(Handle).Dpi / 96.0;
            _size = (AppWindow.Size.Width / scale, AppWindow.Size.Height / scale);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or COMException)
        {
            // The size is not remembered; the next show uses the one before.
            Debug.WriteLine($"Settings size not remembered: {ex.GetType().Name}");
        }

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = false;
        }

        Hiding?.Invoke(this, EventArgs.Empty);
        AppWindow.Hide();
        Trace.WriteLine("Noto.Settings closed");
        Hidden?.Invoke(this, EventArgs.Empty);
    }
}
