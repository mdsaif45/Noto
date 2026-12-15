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
/// <see cref="SettingsPage"/>, created by <c>App</c> when Settings is first opened and destroyed when it is closed.
/// </summary>
/// <remarks>
/// <para>
/// <b>Normal chrome.</b> Windows' own title bar and frame, a solid background, no backdrop, no docking: none of the
/// drawer's frame code applies. The title is not exactly "Noto" (the harness picks the drawer by that title).
/// </para>
/// <para>
/// <b>Closing it never ends the application</b>: only the drawer's <c>Closed</c> does (ADR-014). A recorder still
/// listening gives its chord back first, and the page and the size are remembered for this session only.
/// </para>
/// </remarks>
public sealed partial class SettingsWindow : Window
{
    // The wanted size and the smallest one, in DIP (decision D5): the placement fits them to the display.
    private const double DefaultWidthDip = 760;
    private const double DefaultHeightDip = 600;

    // The last page and size, for the session only (D3, D5): in memory, never stored, gone when Noto ends.
    private static string _lastPage = "General";
    private static (double Width, double Height)? _lastSize;

    // The drawer is topmost while shown; where this window cannot be placed clear of it, it is raised while active (D4).
    private bool _raiseWhileActive;

    internal SettingsWindow(SettingsContext context, IReadOnlyDictionary<GlobalAction, string?> hotkeyMessages)
    {
        InitializeComponent();

        Handle = WindowHandle.FromHwnd(WindowNative.GetWindowHandle(this));
        SettingsContent.SelectPage(_lastPage);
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
    }

    /// <summary>The window, for the platform layer: its presence, and the recorder's owner.</summary>
    internal WindowHandle Handle { get; }

    /// <summary>The settings, for the application to hear what they ask for (an import, the tour).</summary>
    internal SettingsPage Page => SettingsContent;

    /// <summary>The window's smallest size, in DIP.</summary>
    internal static (double Width, double Height) MinimumDip => (640, 480);

    /// <summary>The size the window is wanted at, in DIP: the one the user left it at this session, else the default.</summary>
    internal static (double Width, double Height) WantedDip => _lastSize ?? (DefaultWidthDip, DefaultHeightDip);

    /// <summary>The user's theme, on the page: a solid, token background in it, and the dialogs it opens follow it.</summary>
    internal void ApplyTheme(ElementTheme theme) => SettingsContent.RequestedTheme = theme;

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

        Close();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs e)
    {
        bool active = e.WindowActivationState != WindowActivationState.Deactivated;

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
        // A recorder still listening gives the chord back before the page goes.
        SettingsContent.CancelRecording();
        _lastPage = SettingsContent.CurrentPage;

        try
        {
            double scale = DisplayMonitors.ForWindow(Handle).Dpi / 96.0;
            _lastSize = (AppWindow.Size.Width / scale, AppWindow.Size.Height / scale);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or COMException)
        {
            // The size is not remembered; the next one is the default.
            Debug.WriteLine($"Settings size not remembered: {ex.GetType().Name}");
        }

        Trace.WriteLine("Noto.Settings closed");
    }
}
