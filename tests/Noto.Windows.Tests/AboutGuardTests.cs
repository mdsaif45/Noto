using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Help's About rows (#315) in the source: the version is one helper's reading of the assembly, shared with a backup;
/// Copy version puts one line on the clipboard and says a busy clipboard on the page's notice line; Open logs folder
/// goes through the data folder's shell launch and creates nothing; and the code reads no note and opens no address.
/// What the running page shows, copies and opens is Invoke-Settings.ps1 case 29's.
/// </summary>
public sealed class AboutGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string About = Code(Path.Join(Windows, "SettingsPage.About.cs"));
    private static readonly string App = Code(Path.Join(Windows, "App.xaml.cs"));
    private static readonly XDocument PageXaml = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));

    [Fact]
    public void The_version_is_read_once_by_the_shared_helper_for_the_page_and_for_a_backup()
    {
        Assert.Contains("AppVersion.Of(typeof(SettingsPage).Assembly)", About, StringComparison.Ordinal);
        Assert.Contains("AppVersion.Of(typeof(DataPortability).Assembly)", Code(Path.Join(Windows, "DataPortability.cs")), StringComparison.Ordinal);

        // The informational version is read nowhere else in the window project.
        var readers = Directory.EnumerateFiles(Windows, "*.cs")
            .Where(f => Code(f).Contains("AssemblyInformationalVersion", StringComparison.Ordinal))
            .Select(Path.GetFileName);
        Assert.Empty(readers);

        // Shown without the whole commit: a release its number, a test build (one given no version) its number and a short commit.
        Assert.Contains("AboutVersionText.Text = $\"Version {AppVersion.BriefOf(typeof(SettingsPage).Assembly)}\";", About, StringComparison.Ordinal);
        XDocument project = XDocument.Load(Path.Join(Windows, "Noto.Windows.csproj"));
        XElement mark = project.Descendants("AssemblyMetadata").Single();
        Assert.Equal(("TestBuild", "true"), ((string?)mark.Attribute("Include"), (string?)mark.Attribute("Value")));
        Assert.Equal("'$(NotoTestBuild)' == 'true'", (string?)mark.Parent!.Attribute("Condition"));

        // Asked in a property: an item is read after the SDK has given every build a version, so there it would never be empty.
        Assert.Equal("'$(Version)' == ''", (string?)project.Descendants("NotoTestBuild").Single().Attribute("Condition"));
        Assert.Contains("\"-p:Version=$Version\"", File.ReadAllText(SourcePath("tools", "packaging", "New-Release.ps1")), StringComparison.Ordinal);
    }

    [Fact]
    public void Copy_version_puts_one_line_on_the_clipboard_and_a_busy_clipboard_is_said_on_the_notice_line()
    {
        string copy = Regex.Match(About, @"private void OnCopyVersionClick\([\s\S]*?\n    \}").Value;

        Assert.Contains("package.SetText(AppVersion.Line(BuildVersion, Environment.OSVersion.Version.ToString(3)));", copy, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(copy, @"\.SetText\("));
        Assert.Matches(@"catch \(COMException\)\s*\{[^}]*ShowNotice\(""Nothing was copied: another app is using the clipboard\. Try again\.""\);\s*return;\s*\}", copy);
        Assert.Contains("AboutStatusText.Text = \"Copied the version.\";", copy, StringComparison.Ordinal);
    }

    [Fact]
    public void Open_logs_folder_uses_the_data_folders_shell_launch_and_creates_nothing()
    {
        Assert.Matches(@"\(\) => ShellLaunch\.OpenFolder\(paths\.Root\),\s*\(\) => Directory\.Exists\(paths\.LogsDirectory\),\s*\(\) => ShellLaunch\.OpenFolder\(paths\.LogsDirectory\),", App);
        Assert.Contains("_context.LogsExist()", About, StringComparison.Ordinal);
        Assert.Contains("\"There are no logs yet.\"", About, StringComparison.Ordinal);
        Assert.Contains("_context.OpenLogsFolder()", About, StringComparison.Ordinal);

        foreach (string creates in new[] { "CreateDirectory", "Directory.Create", "File.Create", "File.Write", "Process.Start" })
        {
            Assert.DoesNotContain(creates, About, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_about_code_reads_no_note_content_opens_no_address_and_stores_no_setting()
    {
        string[] forbidden =
        [
            "Note", "FolderId", "Search", "Preferences", "SettingKeys", "ISettingsStore", ".Write(", "Registry",
            "Launcher", "Uri", "http", "OpenLink", "Inspect(", "WebView", "HttpClient", "Socket", "Portability",
        ];

        // "ShowNotice" and "Notice" are the page's own message line, not a note.
        string code = About.Replace("ShowNotice", string.Empty, StringComparison.Ordinal);
        var used = forbidden.Where(f => code.Contains(f, StringComparison.Ordinal)).ToList();

        Assert.True(used.Count == 0, "The About code reaches beyond the version, the clipboard and the logs folder: " + string.Join(", ", used));
    }

    [Fact]
    public void Every_about_control_is_a_named_button_with_help_text_in_the_help_section_and_the_headings_are_unchanged()
    {
        foreach (string name in new[] { "CopyVersionButton", "OpenLogsButton" })
        {
            XElement button = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

            Assert.Equal("Button", button.Name.LocalName);
            Assert.False(string.IsNullOrWhiteSpace((string?)button.Attribute("AutomationProperties.Name")));
            Assert.False(string.IsNullOrWhiteSpace((string?)button.Attribute("AutomationProperties.HelpText")));
            Assert.Equal("{StaticResource SettingButtonStyle}", (string?)button.Attribute("Style"));
        }

        // They follow the Welcome tour on the About page, which is the last, so Tab reaches them after it.
        XElement about = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "AboutPage");
        var buttons = about.Descendants().Where(e => e.Name.LocalName == "Button").Select(e => (string?)e.Attribute(X + "Name"));
        Assert.Equal(["ShowWelcomeButton", "CopyVersionButton", "OpenLogsButton"], buttons);

        // The version is read as text, and the result of copying is announced politely.
        XElement status = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "AboutStatusText");
        Assert.Equal("Polite", (string?)status.Attribute("AutomationProperties.LiveSetting"));
        Assert.Null(status.Attribute("AutomationProperties.Name"));
    }

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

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
