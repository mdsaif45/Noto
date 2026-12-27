using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Noto.Setup;

/// <summary>The installer's one window: installing, then installed with OK, or a failure with Close and Try again.</summary>
public partial class SetupWindow : Window
{
    private static readonly Duration Quick = new(TimeSpan.FromMilliseconds(180));

    private readonly SetupArguments _arguments;
    private Step _step;
    private string? _installed;

    public SetupWindow(SetupArguments arguments)
    {
        _arguments = arguments;
        InitializeComponent();
        Loaded += async (_, _) => await InstallAsync();
    }

    private enum Step
    {
        Installing,
        Installed,
        Failed,
    }

    /// <summary>What the process ends with: 0 when Noto is installed.</summary>
    public int ExitCode { get; private set; } = 1;

    /// <summary>While it installs the window stays: closing it would only hide work that goes on.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = _step == Step.Installing;
    }

    private async Task InstallAsync()
    {
        Show(Step.Installing);
        var install = new VelopackInstall(_arguments);
        var progress = new SetupProgress(VelopackInstall.ExpectedBytes);
        var clock = Stopwatch.StartNew();
        double last = 0;
        long written = 0;
        bool measuring = false;
        Progress.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
        Progress.Value = 0;

        // Drawn every frame's worth, measured beside it: reading the folder must never hold the window.
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        timer.Tick += async (_, _) =>
        {
            double now = clock.Elapsed.TotalSeconds;
            Progress.Value = progress.Next(now - last, written);
            last = now;

            if (!measuring)
            {
                measuring = true;
                written = Math.Max(written, await Task.Run(install.WrittenBytes));
                await Task.Delay(150);
                measuring = false;
            }
        };
        timer.Start();

        int code = await Task.Run(install.Run);
        timer.Stop();
        ExitCode = code;

        if (code != 0)
        {
            Show(Step.Failed);
            return;
        }

        _installed = install.Executable;
        await FillAsync();
        Show(Step.Installed);
    }

    /// <summary>The line goes to its end, and is seen there, before it makes way for the button.</summary>
    private async Task FillAsync()
    {
        if (SystemParameters.ClientAreaAnimation)
        {
            Progress.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase() });
            await Task.Delay(430);
        }
        else
        {
            Progress.Value = 1;
        }
    }

    private void Show(Step step)
    {
        _step = step;
        (Heading.Text, Line.Text) = step switch
        {
            Step.Installed => ("Noto installed successfully", "Ctrl+Alt+Win+Space shows and hides it from any app."),
            Step.Failed => ("Noto could not be installed", "Please try again. Your notes are not affected."),
            _ => ("Installing Noto", "This takes a few seconds."),
        };
        Progress.Visibility = step == Step.Installing ? Visibility.Visible : Visibility.Collapsed;
        Buttons.Visibility = step == Step.Installing ? Visibility.Collapsed : Visibility.Visible;
        CloseButton.Visibility = step == Step.Failed ? Visibility.Visible : Visibility.Collapsed;
        MainButton.Content = step == Step.Failed ? "Try again" : "OK";

        if (step == Step.Installing)
        {
            return;
        }

        if (SystemParameters.ClientAreaAnimation)
        {
            foreach (UIElement part in new UIElement[] { Heading, Line, Buttons })
            {
                part.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Quick));
            }
        }

        // The end is heard as well as seen, and Enter answers it. Nothing is brought in front of what the person is doing meanwhile.
        _ = MainButton.Focus();
        UIElementAutomationPeer.CreatePeerForElement(Heading)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private async void OnMain(object sender, RoutedEventArgs e)
    {
        if (_step == Step.Failed)
        {
            await InstallAsync();
            return;
        }

        try
        {
            // Started from here, while this window is in front, so Noto may come to the front too.
            if (_installed is not null)
            {
                using Process? noto = Process.Start(new ProcessStartInfo(_installed) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(_installed)! });
            }
        }
        catch (Win32Exception)
        {
            // Installed all the same: it is in the Start menu.
        }

        Close();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
