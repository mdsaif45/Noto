using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.Setup;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The installer's own window (src/Noto.Setup, ADR-008): what it passes to Velopack's Setup, how its line moves, and, in the
/// source, that it asks for no administrator, needs nothing installed first and leaves the installing to Velopack.
/// </summary>
public sealed class SetupTests
{
    private static readonly string Folder = Path.GetDirectoryName(SourcePath("src", "Noto.Setup", "Noto.Setup.csproj"))!;

    [Theory]
    [InlineData(new string[0], false, null, "--silent")]
    [InlineData(new[] { "--silent" }, true, null, "--silent")]
    [InlineData(new[] { "-s" }, true, null, "-s")]
    [InlineData(new[] { "--installto", @"C:\Some where\Noto" }, false, @"C:\Some where\Noto", @"--installto ""C:\Some where\Noto"" --silent")]
    [InlineData(new[] { "-t", @"D:\x\" }, false, @"D:\x\", @"-t D:\x\ --silent")]
    [InlineData(new[] { "--log", @"C:\a b\", "" }, false, null, @"--log ""C:\a b\\"" """" --silent")]
    [InlineData(new[] { "say \"hi\"" }, false, null, @"""say \""hi\"""" --silent")]
    [InlineData(new[] { "--installto" }, false, null, "--installto --silent")]
    public void Every_argument_reaches_velopack_as_it_was_given_and_it_is_always_silent(string[] given, bool silent, string? folder, string passed)
    {
        SetupArguments arguments = SetupArguments.Parse(given);

        Assert.Equal((silent, folder, passed), (arguments.IsSilent, arguments.InstallFolder, arguments.Passed));
    }

    [Fact]
    public void The_line_follows_what_is_written_never_goes_back_and_is_never_full_by_itself()
    {
        var progress = new SetupProgress(1000);
        double before = 0;

        // Written, then the folder is replaced (an upgrade) and nothing can be read for a while, then more than was expected.
        foreach (long written in new long[] { 0, 100, 400, 0, 0, 700, 1000, 5000 })
        {
            for (int i = 0; i < 40; i++)
            {
                double now = progress.Next(0.033, written);
                Assert.InRange(now, before, SetupProgress.Most);
                before = now;
            }
        }

        Assert.InRange(before, 0.75, SetupProgress.Most);
        Assert.Equal(before, progress.Next(0, 5000));
        Assert.Equal(before, progress.Next(-1, 5000));
    }

    [Fact]
    public void The_files_fill_most_of_the_line_and_it_still_moves_while_velopack_finishes()
    {
        var progress = new SetupProgress(1000);

        for (int i = 0; i < 60; i++)
        {
            _ = progress.Next(0.033, 500);
        }

        Assert.InRange(progress.Shown, 0.35, 0.4);

        for (int i = 0; i < 60; i++)
        {
            _ = progress.Next(0.033, 1000);
        }

        // The files are there. The shortcut, the first start and the Apps entry take another four seconds: each one is seen to pass.
        double written = progress.Shown;
        Assert.InRange(written, 0.68, 0.8);

        for (int second = 0; second < 4; second++)
        {
            double before = progress.Shown;
            _ = progress.Next(1, 1000);
            Assert.InRange(progress.Shown - before, 0.015, 0.1);
        }
    }

    [Fact]
    public void With_nothing_to_measure_the_line_still_moves_slowly_and_stops_short()
    {
        var progress = new SetupProgress(0);
        double early = progress.Next(3, 0);

        for (int i = 0; i < 600; i++)
        {
            _ = progress.Next(1, 0);
        }

        Assert.InRange(early, 0.05, 0.2);
        Assert.InRange(progress.Shown, 0.8, 0.9);
    }

    [Fact]
    public void It_asks_for_no_administrator_and_needs_nothing_installed_first()
    {
        XElement level = XDocument.Load(Path.Join(Folder, "app.manifest")).Descendants().Single(e => e.Name.LocalName == "requestedExecutionLevel");
        Assert.Equal("asInvoker", (string?)level.Attribute("level"));

        // .NET Framework 4.7.2 is in every Windows Noto runs on; a package or a project would have to ship beside the one file.
        XDocument project = XDocument.Load(Path.Join(Folder, "Noto.Setup.csproj"));
        Assert.Equal("net472", project.Descendants("TargetFramework").Single().Value);
        Assert.Empty(project.Descendants("PackageReference"));
        Assert.Empty(project.Descendants("ProjectReference"));
        Assert.Equal("app.manifest", project.Descendants("ApplicationManifest").Single().Value);
    }

    [Fact]
    public void Velopack_installs_and_the_window_only_shows_it()
    {
        string install = File.ReadAllText(Path.Join(Folder, "VelopackInstall.cs"));
        string all = string.Concat(Directory.EnumerateFiles(Folder, "*.cs").Select(File.ReadAllText));

        // The one folder it makes and removes is its own temporary one; it writes no registry value and reads nothing of the notes.
        Assert.Single(Regex.Matches(all, @"Directory\.CreateDirectory\(work\)"));
        Assert.Single(Regex.Matches(all, @"Directory\.Delete\("));
        Assert.Contains("Remove(work);", install, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"SetValue\(|CreateSubKey|DeleteSubKey|noto\.db|HttpClient|WebClient", all);

        // Closing is refused while it installs, and the installed Noto is started by OK alone.
        string window = File.ReadAllText(Path.Join(Folder, "SetupWindow.xaml.cs"));
        Assert.Contains("e.Cancel = _step == Step.Installing;", window, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(window, @"Process\.Start\("));

        // The folder it measures is where Velopack puts the same pack.
        string release = File.ReadAllText(SourcePath("tools", "packaging", "New-Release.ps1"));
        string packId = Regex.Match(release, @"'--packId', '([^']+)'").Groups[1].Value;
        Assert.Contains($">{packId}</SetupPackId>", File.ReadAllText(Path.Join(Folder, "Noto.Setup.csproj")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_release_puts_velopacks_setup_in_the_window_under_the_same_name()
    {
        string release = File.ReadAllText(SourcePath("tools", "packaging", "New-Release.ps1"));

        Assert.Contains("\"-p:SetupPayload=$velopack\" \"-p:SetupBytes=$bytes\"", release, StringComparison.Ordinal);
        Assert.Contains("Copy-Item (Join-Path $window 'Noto.Setup.exe') $setup", release, StringComparison.Ordinal);
        Assert.Contains("$setup = Join-Path $out 'Noto.App-win-Setup.exe'", release, StringComparison.Ordinal);
        Assert.DoesNotContain("splash", release, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Its_colours_are_notos_own()
    {
        XDocument colors = XDocument.Load(SourcePath("src", "Noto.UI", "Themes", "Colors.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        string look = File.ReadAllText(Path.Join(Folder, "Look.cs"));

        foreach ((string mine, string token) in new[] { ("Surface", "SurfaceWindowBrush"), ("Ink", "TextPrimaryBrush"), ("InkSecondary", "TextSecondaryBrush"), ("Control", "SurfaceControlBrush"), ("Action", "ActionFillBrush"), ("OnAction", "TextOnActionBrush") })
        {
            string Of(string theme) => colors.Descendants().Single(e => (string?)e.Attribute(x + "Key") == theme && e.Name.LocalName == "ResourceDictionary")
                .Elements().Single(e => (string?)e.Attribute(x + "Key") == token).Attribute("Color")!.Value.TrimStart('#');
            Assert.Contains($"resources[\"{mine}\"] = Brush(light ? 0x{Of("Light")} : 0x{Of("Dark")});", look, StringComparison.Ordinal);
        }
    }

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
