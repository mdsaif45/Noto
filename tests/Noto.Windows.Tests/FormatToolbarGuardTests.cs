using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// F8 (#151) in the source: the quick-formatting toolbar runs the editor's own commands (ADR-017 §3, no second
/// formatting path), never takes focus from the text, and a highlight is drawn from the theme in the editor and on the
/// card. What a real selection does is Invoke-Editor.ps1's case 21, and where the bar sits for each placement its case 30.
/// </summary>
public sealed class FormatToolbarGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "NoteEditorHost.xaml"))!;

    [Fact]
    public void Its_buttons_are_the_editors_commands_and_never_take_focus()
    {
        XElement bar = XDocument.Load(Path.Join(Windows, "NoteEditorHost.xaml")).Descendants(Xaml + "Popup").Single(p => (string?)p.Attribute(X + "Name") == "FormatBar");
        var buttons = bar.Descendants(Xaml + "Button").ToList();

        Assert.Equal(["Bold", "Italic", "Highlight", "Strikethrough", "Underline", "Link", "Code", "Bullets"], buttons.Select(b => (string?)b.Attribute("Tag")));
        Assert.All(buttons, b =>
        {
            Assert.Equal("False", (string?)b.Attribute("IsTabStop"));
            Assert.Equal("False", (string?)b.Attribute("AllowFocusOnInteraction"));
            Assert.Equal("OnToolbarClick", (string?)b.Attribute("Click"));
            Assert.NotNull(b.Attribute("AutomationProperties.Name"));
        });

        string toolbar = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Toolbar.cs"));
        Assert.Contains("Enum.TryParse(name, out EditorCommand command)", toolbar, StringComparison.Ordinal);
        Assert.Contains("_ = Run(command);", toolbar, StringComparison.Ordinal);
        Assert.Contains("if (FormatToolbarPlacement == FormatToolbarPlacement.Off || _mode != NoteMode.Markdown || _selection.IsCaret || NoteEditor.FocusState == FocusState.Unfocused)", toolbar, StringComparison.Ordinal);
    }

    [Fact]
    public void Where_it_sits_is_the_cores_placement_rule_and_the_setting_is_one_named_three_way_choice()
    {
        string toolbar = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Toolbar.cs"));
        Assert.Contains("FormatToolbarLayout.Side(FormatToolbarPlacement, roomAbove, roomBelow) == FormatToolbarSide.Below ? below : above;", toolbar, StringComparison.Ordinal);
        Assert.Contains("double below = top + selected.Height + ToolbarGap;", toolbar, StringComparison.Ordinal);
        Assert.Contains("Math.Max(0, Math.Min(left, ActualWidth - bar.Width))", toolbar, StringComparison.Ordinal);

        // The app applies it at once, at start and on every change, with no restart.
        string app = File.ReadAllText(Path.Join(Windows, "App.xaml.cs"));
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(app, @"NoteEditorHost\.FormatToolbarPlacement = preferences\.FormatToolbar;"));
        Assert.Contains("key == SettingKeys.EditorFormatToolbarPlacement", app, StringComparison.Ordinal);

        // Settings: exactly Above, Below, Off, named and described like its neighbours, written through the typed preferences.
        XElement choice = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml")).Descendants(Xaml + "ComboBox").Single(c => (string?)c.Attribute(X + "Name") == "FormatToolbarSetting");
        Assert.Equal(["Above", "Below", "Off"], choice.Elements(Xaml + "ComboBoxItem").Select(i => (string?)i.Attribute("Tag")));
        Assert.Equal(["Above the selection", "Below the selection", "Off"], choice.Elements(Xaml + "ComboBoxItem").Select(i => (string?)i.Attribute("Content")));
        Assert.Equal("Formatting toolbar", (string?)choice.Attribute("AutomationProperties.Name"));
        Assert.False(string.IsNullOrWhiteSpace((string?)choice.Attribute("AutomationProperties.HelpText")));
        Assert.Equal("OnFormatToolbarChanged", (string?)choice.Attribute("SelectionChanged"));

        string page = File.ReadAllText(Path.Join(Windows, "SettingsPage.xaml.cs"));
        Assert.Contains("Select(FormatToolbarSetting, preferences.FormatToolbar.ToString());", page, StringComparison.Ordinal);
        Assert.Contains("p.SetFormatToolbar(Selected<FormatToolbarPlacement>(FormatToolbarSetting))", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_chord_button_names_its_chord_in_the_tooltip_and_as_its_accelerator_key()
    {
        // shortcuts.md rule 5. UIA spells a chord Control+Shift+E; the tooltip spells it Ctrl+Shift+E. Highlight has none.
        XElement bar = XDocument.Load(Path.Join(Windows, "NoteEditorHost.xaml")).Descendants(Xaml + "Popup").Single(p => (string?)p.Attribute(X + "Name") == "FormatBar");
        var chords = new Dictionary<string, string>
        {
            ["ToolbarBold"] = "B",
            ["ToolbarItalic"] = "I",
            ["ToolbarStrikethrough"] = "Shift+E",
            ["ToolbarUnderline"] = "U",
            ["ToolbarLink"] = "K",
            ["ToolbarCode"] = "E",
            ["ToolbarBullets"] = "L",
        };

        foreach (XElement button in bar.Descendants(Xaml + "Button"))
        {
            string id = (string)button.Attribute(X + "Name")!;
            string? tip = (string?)button.Attribute("ToolTipService.ToolTip");
            string? key = (string?)button.Attribute("AutomationProperties.AcceleratorKey");

            if (!chords.TryGetValue(id, out string? chord))
            {
                Assert.Equal("ToolbarHighlight", id);
                Assert.Equal("Highlight", tip);
                Assert.Null(key);
                continue;
            }

            Assert.EndsWith($"(Ctrl+{chord})", tip, StringComparison.Ordinal);
            Assert.Equal($"Control+{chord}", key);
        }
    }

    [Fact]
    public void A_highlight_is_the_cores_command_and_drawn_from_the_theme_in_the_editor_and_on_the_card()
    {
        string host = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.xaml.cs"));
        Assert.Contains("EditorCommand.Highlight => MarkdownCommands.ToggleHighlight,", host, StringComparison.Ordinal);

        string styling = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Styling.cs"));
        Assert.Contains("MarkdownSpanKind.Highlight => Look.Mark,", styling, StringComparison.Ordinal);

        Assert.Contains("MarkBrush=\"{ThemeResource MarkBrush}\"", File.ReadAllText(Path.Join(Windows, "NoteEditorHost.xaml")), StringComparison.Ordinal);
        Assert.Contains("MarkBrush=\"{ThemeResource MarkBrush}\"", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")), StringComparison.Ordinal);
        Assert.Contains("new TextHighlighter { Background = MarkBrush, Foreground = MarkTextBrush }", File.ReadAllText(Path.Join(Windows, "MarkdownReadView.cs")), StringComparison.Ordinal);
    }

    /// <summary>Walks up to the repository root; a guard that silently skips is worse than none.</summary>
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
