using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The data folder action (Slice 1, parity J36). Only what can be tested without opening Explorer: a folder that does
/// not exist is refused before anything is handed to the shell, and is never created.
/// </summary>
public sealed class ShellLaunchTests
{
    [Fact]
    public void A_folder_that_does_not_exist_is_refused_and_not_created()
    {
        string missing = Path.Join(Path.GetTempPath(), "noto-shell-" + Guid.NewGuid().ToString("N"));

        Assert.False(ShellLaunch.OpenFolder(missing));
        Assert.False(Directory.Exists(missing));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_folder_is_a_programming_error(string folder)
    {
        Assert.ThrowsAny<ArgumentException>(() => ShellLaunch.OpenFolder(folder));
    }

    [Fact]
    public void The_startup_apps_page_is_windows_own_settings_uri()
    {
        Assert.Equal("ms-settings:startupapps", ShellLaunch.StartupAppsSettings);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file://server/share/x.txt")]
    [InlineData("ms-settings:privacy")]
    [InlineData("relative.txt")]
    public void A_refused_link_is_never_handed_to_the_shell(string destination)
    {
        Assert.Equal(LinkOpening.Refused, ShellLaunch.OpenLink(destination, confirmed: true));
    }

    [Fact]
    public void A_local_target_that_is_gone_is_reported_not_opened()
    {
        string missing = Path.Join(Path.GetTempPath(), "noto-link-" + Guid.NewGuid().ToString("N"), "gone.pdf");

        Assert.Equal(LinkOpening.Missing, ShellLaunch.OpenLink(Noto.Core.Links.LinkTarget.ForPath(missing), confirmed: true));
    }

    [Fact]
    public void A_program_is_not_opened_without_the_users_agreement()
    {
        string folder = Directory.CreateTempSubdirectory("noto-link-").FullName;
        try
        {
            string program = Path.Join(folder, "run.cmd");
            File.WriteAllText(program, "exit /b 0");
            string link = Noto.Core.Links.LinkTarget.ForPath(program);

            LinkCheck check = ShellLaunch.Inspect(link);
            Assert.True(check is { Exists: true, IsFolder: false, AsksFirst: true });
            Assert.Equal(LinkOpening.NotConfirmed, ShellLaunch.OpenLink(link));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_folder_and_a_document_open_without_asking()
    {
        string folder = Directory.CreateTempSubdirectory("noto-link-").FullName;
        try
        {
            string document = Path.Join(folder, "notes.txt");
            File.WriteAllText(document, "x");

            Assert.True(ShellLaunch.Inspect(Noto.Core.Links.LinkTarget.ForPath(folder)) is { Exists: true, IsFolder: true, AsksFirst: false });
            Assert.True(ShellLaunch.Inspect(Noto.Core.Links.LinkTarget.ForPath(document)) is { Exists: true, IsFolder: false, AsksFirst: false });
            Assert.True(ShellLaunch.Inspect("https://example.com") is { Kind: Noto.Core.Links.LinkKind.Web, Exists: true, AsksFirst: false });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Opening_a_link_traces_its_kind_and_outcome_never_its_address()
    {
        // Quality gates: no user paths or content in traces. The one trace OpenLink writes names no address.
        string code = File.ReadAllText(System.IO.Path.Join(SourceRoot(), "Noto.Platform.Windows", "ShellLaunch.cs"));
        var traces = System.Text.RegularExpressions.Regex.Matches(code, @"Trace\.WriteLine\([^;]*;").Select(m => m.Value).ToList();
        Assert.Contains(traces, t => t.Contains("Noto.Link open", StringComparison.Ordinal));
        Assert.All(traces, t => Assert.DoesNotMatch(@"Address|destination|target|\{check\}", t));
    }

    private static string SourceRoot()
    {
        for (var d = new DirectoryInfo(Path.GetDirectoryName(typeof(ShellLaunchTests).Assembly.Location)!); d is not null; d = d.Parent)
        {
            string src = Path.Join(d.FullName, "src");
            if (Directory.Exists(Path.Join(src, "Noto.Windows")))
            {
                return src;
            }
        }

        throw new DirectoryNotFoundException("src");
    }

    [Fact]
    public void Every_launch_of_a_note_link_goes_through_OpenLink()
    {
        // The one checked entry point (ADR-019 §2): nothing else in the application hands a destination to the shell.
        string windows = Path.GetDirectoryName(typeof(ShellLaunchTests).Assembly.Location)!;
        for (var d = new DirectoryInfo(windows); d is not null; d = d.Parent)
        {
            string src = Path.Join(d.FullName, "src");
            if (Directory.Exists(Path.Join(src, "Noto.Windows")))
            {
                var files = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                    .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                    .ToList();

                // The installer's window is a program of its own that never sees a note: it starts Velopack's Setup and then the
                // Noto it installed, both by their path and never through the shell.
                var setup = files.Where(f => f.Contains($"{Path.DirectorySeparatorChar}Noto.Setup{Path.DirectorySeparatorChar}", StringComparison.Ordinal)).ToList();
                string installer = string.Join('\n', setup.Select(File.ReadAllText));
                Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(installer, @"Process\.Start\("));
                Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(installer, @"new ProcessStartInfo\([^)]*\) \{ UseShellExecute = false,"));
                files = files.Except(setup).ToList();

                string code = string.Join('\n', files.Where(f => Path.GetFileName(f) != "Relaunch.cs").Select(File.ReadAllText));
                Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(code, @"Process\.Start\("));
                Assert.DoesNotMatch(@"Launcher\.Launch(Uri|File|Folder)", code);

                // The one other start is Noto's own executable after a restore (ADR-020 §3): never the shell, never a
                // destination from a note.
                string relaunch = File.ReadAllText(files.Single(f => Path.GetFileName(f) == "Relaunch.cs"));
                Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(relaunch, @"Process\.Start\("));
                Assert.Contains("if (Environment.ProcessPath is not { } executable)", relaunch, StringComparison.Ordinal);
                Assert.Contains("new ProcessStartInfo(executable) { UseShellExecute = false };", relaunch, StringComparison.Ordinal);
                return;
            }
        }

        Assert.Fail("src not found");
    }
}
