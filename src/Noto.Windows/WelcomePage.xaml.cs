using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Workspace;
using Noto.Platform.Windows;
using Noto.UI.Controls;
using Windows.System;

namespace Noto;

/// <summary>One line of a step as it is shown: its mark, the words that start it, and the rest.</summary>
internal sealed record WelcomeRow(string Glyph, string Lead, string Rest);

/// <summary>Start Noto with Windows as the welcome offers it: read from Windows, and set there (ADR-015).</summary>
/// <param name="State">What Windows has; <see langword="null"/> when this copy of Noto cannot be registered.</param>
/// <param name="Set">Turns it on or off; what Windows has afterwards.</param>
internal sealed record LoginStartupChoice(Func<LoginStartupState?> State, Func<bool, LoginStartupState?> Set);

/// <summary>
/// The welcome's surface (ADR-021): shows the tour's current step and moves through it. What the steps say, and how
/// far the tour may move, is <see cref="WelcomeTour"/>'s; recording how it ended is the composition root's.
/// </summary>
public sealed partial class WelcomePage : UserControl
{
    private WelcomeTour? _tour;
    private LoginStartupChoice? _startup;
    private bool _showingStartup;

    public WelcomePage()
    {
        InitializeComponent();
    }

    /// <summary>The welcome was finished (Get started) or skipped (Skip, Escape).</summary>
    public event EventHandler<WelcomeState>? Ended;

    /// <summary>Shows <paramref name="tour"/> from its current step, offering <paramref name="startup"/> on the step that does.</summary>
    internal void Show(WelcomeTour tour, LoginStartupChoice? startup)
    {
        _tour = tour ?? throw new ArgumentNullException(nameof(tour));
        _startup = startup;

        // A mark for each step, however many the tour has.
        WelcomeMarks.ColumnDefinitions.Clear();
        WelcomeMarks.Children.Clear();

        for (int i = 0; i < tour.Steps.Count; i++)
        {
            var mark = new Border();
            Grid.SetColumn(mark, i);
            WelcomeMarks.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            WelcomeMarks.Children.Add(mark);
        }

        ShowStep(announce: false);
    }

    /// <summary>The primary action, Next or Get started: where focus goes back to when Settings opened over it is left.</summary>
    internal Control PrimaryButton => WelcomeNextButton;

    /// <summary>Puts keyboard focus on the primary action, Next or Get started.</summary>
    internal void FocusPrimary() => _ = WelcomeNextButton.Focus(FocusState.Programmatic);

    /// <summary>Ends the welcome: <see cref="WelcomeState.Completed"/> or <see cref="WelcomeState.Skipped"/>.</summary>
    internal void End(WelcomeState outcome) => Ended?.Invoke(this, outcome);

    /// <summary>
    /// The page is one element in UI Automation, WelcomeRoot, named Welcome to Noto, holding its controls: a
    /// UserControl has no automation peer of its own (as SettingsPage).
    /// </summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    /// <summary>
    /// Enter that no button took is the primary action's. A focused button takes its own Enter first, so Enter on
    /// Back goes back and Enter on Skip skips.
    /// </summary>
    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (e.Key == VirtualKey.Enter && !e.Handled)
        {
            e.Handled = true;
            Primary();
            return;
        }

        base.OnKeyDown(e);
    }

    private void ShowStep(bool announce)
    {
        if (_tour is not { } tour)
        {
            return;
        }

        WelcomeStep step = tour.Current;
        WelcomeProgressText.Text = tour.Progress;

        for (int i = 0; i < WelcomeMarks.Children.Count; i++)
        {
            ((Border)WelcomeMarks.Children[i]).Style = (Style)Application.Current.Resources[i <= tour.Index ? "StepMarkDoneStyle" : "StepMarkStyle"];
        }

        WelcomeTitle.Text = step.Title;
        WelcomeSummary.Text = step.Summary;

        WelcomeLines.ItemsSource = step.Lines.Select(line => new WelcomeRow(GlyphOf(line.Mark), line.Lead, line.Rest)).ToList();

        // Read from Windows as the step is shown, never remembered. A copy that cannot be registered is not offered it.
        LoginStartupState? startup = step.OffersStartup ? _startup?.State() : null;
        WelcomeStartup.Visibility = startup is null ? Visibility.Collapsed : Visibility.Visible;
        if (startup is { } state)
        {
            ShowStartup(state, failed: false);
        }

        // Not on the first step, where there is nothing to go back to: absent rather than disabled, so the row does not
        // show a control that does nothing (a disabled subtle button draws a border it has nowhere else).
        WelcomeBackButton.Visibility = tour.IsFirst ? Visibility.Collapsed : Visibility.Visible;
        WelcomeNextButton.Content = tour.PrimaryLabel;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(WelcomeNextButton, tour.PrimaryLabel);

        if (announce)
        {
            // Focus stays on the button that moved, so the new step is said once: where, what, and its one line.
            FrameworkElementAutomationPeer.FromElement(this)?.RaiseNotificationEvent(
                AutomationNotificationKind.Other,
                AutomationNotificationProcessing.ImportantMostRecent,
                $"{tour.Progress}. {step.Title}. {step.Summary}",
                "NotoWelcome");
        }
    }

    // As Settings shows it (LoginStartupRow): on, off, or turned off in Windows, where Noto may not turn it back on.
    private void ShowStartup(LoginStartupState state, bool failed)
    {
        LoginStartupRow row = LoginStartupRow.For(state);

        _showingStartup = true;
        WelcomeStartupSwitch.IsOn = row.Checked;
        _showingStartup = false;

        WelcomeStartupSwitch.IsEnabled = row.Enabled;
        WelcomeStartupNote.Text = row.TurnedOffInWindows
            ? "Turned off in Windows Startup apps. Turn it back on there."
            : failed ? "That could not be changed. Try again in Settings." : string.Empty;
        WelcomeStartupNote.Visibility = WelcomeStartupNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_showingStartup || _startup is null)
        {
            return;
        }

        // Whatever Windows has afterwards is what is shown, even if it is not what was asked for.
        bool requested = WelcomeStartupSwitch.IsOn;
        LoginStartupState after = _startup.Set(requested) ?? LoginStartupState.Off;
        ShowStartup(after, failed: (after == LoginStartupState.On) != requested);
    }

    private static string GlyphOf(WelcomeMark mark) => mark switch
    {
        WelcomeMark.Keys => Icons.Keyboard,
        WelcomeMark.App => Icons.Note,
        WelcomeMark.Close => Icons.Close,
        WelcomeMark.Add => Icons.Add,
        WelcomeMark.Pin => Icons.Pin,
        WelcomeMark.Order => Icons.Sort,
        WelcomeMark.Edit => Icons.Edit,
        WelcomeMark.Markup => Icons.Heading,
        WelcomeMark.Format => Icons.Bold,
        WelcomeMark.Picture => Icons.Picture,
        WelcomeMark.Search => Icons.Search,
        WelcomeMark.Folder => Icons.Folder,
        WelcomeMark.Backup => Icons.Save,
        WelcomeMark.Export => Icons.Export,
        WelcomeMark.About => Icons.Info,
        _ => throw new ArgumentOutOfRangeException(nameof(mark)),
    };

    private void Primary()
    {
        if (_tour is not { } tour)
        {
            return;
        }

        if (tour.IsLast)
        {
            End(WelcomeState.Completed);
            return;
        }

        _ = tour.Next();
        ShowStep(announce: true);
    }

    private void OnNextClick(object sender, RoutedEventArgs e) => Primary();

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (_tour is not { } tour || !tour.Back())
        {
            return;
        }

        ShowStep(announce: true);

        // Back is gone on the first step, and a collapsed button cannot keep focus: it goes to the primary action.
        if (tour.IsFirst)
        {
            FocusPrimary();
        }
    }

    private void OnSkipClick(object sender, RoutedEventArgs e) => End(WelcomeState.Skipped);
}
