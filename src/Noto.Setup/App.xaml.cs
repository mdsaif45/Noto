using System.Windows;

namespace Noto.Setup;

/// <summary>Starts the one window, or, asked to be silent, installs and ends with Velopack's exit code.</summary>
public sealed partial class App : Application, IDisposable
{
    private Mutex? _only;

    public void Dispose() => _only?.Dispose();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SetupArguments arguments = SetupArguments.Parse(e.Args);

        if (arguments.IsSilent)
        {
            Shutdown(new VelopackInstall(arguments).Run());
            return;
        }

        // One at a time: a second double-click while the first installs would have two of them write the same folder.
        _only = new Mutex(initiallyOwned: true, @"Local\Noto.Setup", out bool first);
        Exit += (_, _) => Dispose();

        if (!first)
        {
            Shutdown(1);
            return;
        }

        Look.Apply(Resources);
        var window = new SetupWindow(arguments);
        window.Closed += (_, _) => Shutdown(window.ExitCode);
        window.Show();
    }
}
