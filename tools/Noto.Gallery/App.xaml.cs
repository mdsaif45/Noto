using Microsoft.UI.Xaml;

namespace Noto.Gallery;

public sealed partial class App : Application
{
    private const string CaptureSwitch = "--capture";

    private Window? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] line = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(line, CaptureSwitch);
        string? folder = at >= 0 && at + 1 < line.Length ? Path.GetFullPath(line[at + 1]) : null;

        if (folder is not null)
        {
            // A part that cannot be drawn ends the process with no word of which: say it where the result is looked for.
            UnhandledException += (_, e) =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Join(folder, "report.txt"), $"{e.Message}{Environment.NewLine}{e.Exception}");
            };
        }

        _window = new GalleryWindow(folder);
    }
}
