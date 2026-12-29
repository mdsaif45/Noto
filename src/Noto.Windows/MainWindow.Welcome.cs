using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Workspace;
using Windows.System;

namespace Noto;

/// <summary>The welcome (ADR-021): opened at the first start of a new workspace, and from Settings > About.</summary>
public sealed partial class MainWindow
{
    // The surface the welcome was opened from, and what had focus there: where leaving it goes back to.
    private UIElement? _welcomeReturn;
    private Control? _welcomeReturnFocus;

    /// <summary>
    /// The welcome tour to show, with the shortcut as it is now. Set once by the composition root; without it, the
    /// welcome does not open.
    /// </summary>
    internal Func<WelcomeTour>? WelcomeTour { get; set; }

    /// <summary>How the welcome ended, Completed or Skipped, for the composition root to record.</summary>
    internal Action<WelcomeState>? WelcomeEnded { get; set; }

    /// <summary>
    /// The name of the folder to make as the welcome ends, or <see langword="null"/> for none: a new workspace is left with
    /// somewhere to write (#415). Asked once each time the welcome ends, before the end is recorded.
    /// </summary>
    internal Func<string?>? FirstFolder { get; set; }

    /// <summary>Start Noto with Windows, as the welcome offers it (ADR-015); without it, the welcome does not.</summary>
    internal LoginStartupChoice? LoginStartup { get; set; }

    /// <summary>Open the welcome once the folder list has first loaded: this start is a new workspace's first.</summary>
    internal bool WelcomeAtStart { get; set; }

    /// <summary>The welcome while it is open; <see langword="null"/> otherwise. At most one exists.</summary>
    private WelcomePage? WelcomeSurface { get; set; }

    /// <summary>
    /// Opens the welcome over whichever surface is showing, which keeps its state, and puts focus on its primary
    /// action. Already open: focus goes to its primary action. Settings, a window of its own (#386), is never over it.
    /// </summary>
    internal void OpenWelcome()
    {
        if (WelcomeTour is null)
        {
            return;
        }

        if (WelcomeSurface is { } open)
        {
            open.FocusPrimary();
            return;
        }

        UIElement from = RecycleBinSurface is { } bin ? bin
            : NoteRoot.Visibility == Visibility.Visible ? NoteRoot
            : PaneRoot;

        _welcomeReturn = from;
        _welcomeReturnFocus = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;

        var page = new WelcomePage();
        Grid.SetColumnSpan(page, 2);
        page.KeyDown += OnWelcomeKeyDown;
        page.Ended += OnWelcomeEnded;
        ((Panel)PaneRoot.Parent).Children.Add(page);
        WelcomeSurface = page;

        page.Show(WelcomeTour(), LoginStartup);
        ArrangePanes();
        page.Visibility = Visibility.Visible;
        Motion.EnterSurface(page, forward: true);

        // After layout: an element made visible this frame cannot take focus until it has been measured.
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, page.FocusPrimary);
        Trace.WriteLine("Noto.Welcome opened");
    }

    /// <summary>Leaves the welcome for the surface it was opened from, with focus back where it was.</summary>
    private void CloseWelcome()
    {
        if (WelcomeSurface is not { } page)
        {
            return;
        }

        UIElement back = _welcomeReturn ?? PaneRoot;
        ((Panel)page.Parent).Children.Remove(page);
        page.KeyDown -= OnWelcomeKeyDown;
        page.Ended -= OnWelcomeEnded;
        WelcomeSurface = null;

        ArrangePanes();
        Motion.EnterSurface(back, forward: false);

        Control restore = _welcomeReturnFocus is { IsLoaded: true, Visibility: Visibility.Visible } previous
            ? previous
            : back == NoteRoot ? NoteList
            : Folders.Count > 0 ? FolderList
            : FolderNameInput;

        _welcomeReturn = null;
        _welcomeReturnFocus = null;
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => restore.Focus(FocusState.Programmatic));
        Trace.WriteLine("Noto.Welcome closed");
    }

    private void OnWelcomeEnded(object? sender, WelcomeState outcome)
    {
        CloseWelcome();

        // Before the end is recorded: a start that stops between the two finds a folder, and owes no welcome.
        if (FirstFolder?.Invoke() is { } name)
        {
            OpenFirstFolder(name);
        }

        WelcomeEnded?.Invoke(outcome);
        Trace.WriteLine($"Noto.Welcome ended {outcome}");
    }

    /// <summary>
    /// Makes a new workspace's first folder and opens it, with the keyboard on its New note button. One that cannot be made
    /// says why over the empty folder list, where a folder can be made by hand.
    /// </summary>
    private void OpenFirstFolder(string name)
    {
        if (!MakeFolder(name))
        {
            return;
        }

        EnterSelectedFolder();

        // After the focus the welcome gives back as it closes, which is queued already.
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, MoveFocusToNotes);
        Trace.WriteLine("Noto.Welcome first folder");
    }

    /// <summary>Escape puts the welcome away as Skip does: it is not opened again at start.</summary>
    private void OnWelcomeKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && WelcomeSurface is { } page)
        {
            e.Handled = true;
            page.End(WelcomeState.Skipped);
        }
    }

    // After the first load, so the folder list's own first focus has already happened and the welcome takes it.
    private void OpenWelcomeAtStart()
    {
        if (WelcomeAtStart)
        {
            WelcomeAtStart = false;
            OpenWelcome();
        }
    }
}
