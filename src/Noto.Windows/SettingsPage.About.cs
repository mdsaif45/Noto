using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Noto.Core.Diagnostics;
using Windows.ApplicationModel.DataTransfer;

namespace Noto;

/// <summary>
/// Help's About rows (#315): which build is running, a line to put in a bug report, and the logs folder. The version is
/// the assembly's, read by the helper a backup uses; the line is the version and Windows' own, never a path, a user name
/// or a note's text. Nothing here reads a note, opens an address or stores a setting.
/// </summary>
public sealed partial class SettingsPage
{
    private static readonly string BuildVersion = AppVersion.Of(typeof(SettingsPage).Assembly);

    private void ShowAbout()
    {
        AboutVersionText.Text = $"Version {AppVersion.BriefOf(typeof(SettingsPage).Assembly)}";
    }

    private void OnCopyVersionClick(object sender, RoutedEventArgs e)
    {
        AboutStatusText.Visibility = Visibility.Collapsed;

        try
        {
            var package = new DataPackage();
            package.SetText(AppVersion.Line(BuildVersion, Environment.OSVersion.Version.ToString(3)));
            Clipboard.SetContent(package);
            Clipboard.Flush();
        }
        catch (COMException)
        {
            // Another app holds the clipboard open: nothing was copied, and the notice line says so, as Copy link does.
            ShowNotice("Nothing was copied: another app is using the clipboard. Try again.");
            return;
        }

        ShowNotice(null);
        AboutStatusText.Text = "Copied the version.";
        AboutStatusText.Visibility = Visibility.Visible;
    }

    private void OnOpenLogsFolderClick(object sender, RoutedEventArgs e)
    {
        if (_context is null)
        {
            return;
        }

        // The log makes its folder when it first writes; asking to see it before then creates nothing.
        ShowNotice(!_context.LogsExist() ? "There are no logs yet."
            : _context.OpenLogsFolder() ? null
            : "The logs folder could not be opened.");
    }
}
