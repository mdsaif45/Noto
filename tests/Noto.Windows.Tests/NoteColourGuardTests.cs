using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// F7 (#150) in the source: a note's colour is chosen from the card's menu, its bar and Ctrl+0 to Ctrl+6, through the
/// one session path; it is painted by the card's own template, so it follows the drawer's theme; it is named in the
/// card's help text and said aloud, so it is never only a colour. What it looks like is the visual harness's to show,
/// and its contrast is DesignSystemGuardTests'. Its style, Background, Bar (#191) or Fill, is a Settings choice applied live.
/// A coloured card is its colour read and edited alike: the editor's background is NoteSurface's (Core).
/// </summary>
public sealed class NoteColourGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
    private static readonly string Palette = Code(Path.Join(Windows, "NotePalette.cs"));
    private static readonly string Card = Code(Path.Join(Windows, "NoteCard.cs"));
    private static readonly XDocument NoteRow = XDocument.Load(SourcePath("src", "Noto.UI", "Styles", "NoteRow.xaml"));

    [Fact]
    public void The_palette_is_the_stored_keys_in_shortcut_order_each_with_a_name()
    {
        // NoteColor.Keys is note1..note6 in Ctrl+1..6 order (ADR-011); the names follow it one for one.
        var keys = Regex.Matches(Palette, @"\(""(note\d)"", ""(\w+)""\)").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(Noto.Core.Notes.NoteColor.Keys, keys);
        Assert.Contains("public static string StateOf(string? key) => NameOf(key) is null ? \"NoColor\" : \"Note\" + key![^1];", Palette, StringComparison.Ordinal);
    }

    [Fact]
    public void The_card_template_paints_each_colour_from_theme_resources_and_none_by_default()
    {
        XElement template = NoteRow.Descendants(Xaml + "ControlTemplate").Single(t => (string?)t.Attribute(X + "Key") == "NoteCardTemplate");
        XElement group = template.Descendants(Xaml + "VisualStateGroup").Single(g => (string?)g.Attribute(X + "Name") == "ColorStates");
        var states = group.Elements(Xaml + "VisualState").ToList();

        Assert.Equal(["NoColor", "Note1", "Note2", "Note3", "Note4", "Note5", "Note6"], states.Select(s => (string?)s.Attribute(X + "Name")));
        Assert.Empty(states[0].Descendants(Xaml + "Setter"));

        for (int n = 1; n <= 6; n++)
        {
            var setters = states[n].Descendants(Xaml + "Setter").ToDictionary(s => (string)s.Attribute("Target")!, s => (string)s.Attribute("Value")!);
            Assert.Equal($"{{ThemeResource Note{n}TintBrush}}", setters["ColorTint.Background"]);
            Assert.Equal($"{{ThemeResource Note{n}MarkerBrush}}", setters["ColorMarker.Background"]);
        }

        // The tint and the marker sit under the content, so they never take a click or cover the text.
        var root = template.Descendants(Xaml + "Grid").Single(g => (string?)g.Attribute(X + "Name") == "Root");
        var children = root.Elements().Select(e => (string?)e.Attribute(X + "Name")).ToList();
        Assert.True(children.IndexOf("ColorTint") < children.IndexOf("Content") && children.IndexOf("ColorMarker") < children.IndexOf("Content"));
    }

    [Fact]
    public void A_colour_is_chosen_from_the_keys_the_menu_and_the_bar_through_one_path()
    {
        // Ctrl+0..6 on the way down, as folding is, so a card and its editor behave the same; before the fold chords.
        string keys = Body(Main, "OnNoteListPreviewKeyDown");
        Assert.True(Index(keys, "TryColorKey(e.Key, out string? colorKey)") < Index(keys, "Ctrl+Alt+Left folds"));
        Assert.Matches(@"if \(IsControlDown\(\) && !IsAltDown\(\) && !IsShiftDown\(\) && TryColorKey\(e\.Key, out string\? colorKey\)\)", keys);

        // The card's menu and its bar list the same items; each one, and each key, goes through ColorCard.
        Assert.Contains("menu.Items.Add(SubMenu(\"Colour\", Icons.Colour, ColorItems(card)));", Main, StringComparison.Ordinal);
        Assert.Contains("foreach (MenuFlyoutItemBase item in ColorItems(card))", Body(Main, "OnCardColorClick"), StringComparison.Ordinal);
        Assert.Contains("Choice(text, \"NoteColour\", card.ColorKey == key, () => ColorCard(card.Id, key), keys);", Body(Main, "ColorItems"), StringComparison.Ordinal);
        Assert.Contains("item.Icon = Swatch(NotePalette.StateOf(key));", Body(Main, "ColorItems"), StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(Main, @"_stack\.SetColor\("));

        // Applied to the card's container, both when a container is (re)used and when the colour changes.
        Assert.Contains("VisualStateManager.GoToState(args.ItemContainer, NotePalette.StateOf(colored.ColorKey), useTransitions: false);", Body(Main, "OnRowContainerContentChanging"), StringComparison.Ordinal);
        Assert.Contains("VisualStateManager.GoToState(container, NotePalette.StateOf(colorKey), useTransitions: false);", Body(Main, "ColorCard"), StringComparison.Ordinal);

        // Never only a colour: named in the help text and said aloud.
        Assert.Contains("NotePalette.NameOf(ColorKey)", Card, StringComparison.Ordinal);
        Assert.Contains("Announce(NotePalette.NameOf(colorKey) is { } name ? $\"Colour: {name}\" : \"No colour\");", Body(Main, "ColorCard"), StringComparison.Ordinal);

        // The command is registered with its handler.
        Assert.Contains(".Register<SetNoteColor, CommandResult>(new SetNoteColorHandler(notes, clock).Handle)", Code(Path.Join(Windows, "App.xaml.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_bar_style_hides_only_the_tint_so_the_marker_and_high_contrast_are_as_they_were()
    {
        // #191: Background is #150's look (no setters); Bar collapses the tint and touches nothing else, so the marker
        // keeps each colour's brush, and high contrast, whose tint is already transparent and whose marker is the window
        // text colour (DesignSystemGuardTests), draws the same in both.
        XElement template = NoteRow.Descendants(Xaml + "ControlTemplate").Single(t => (string?)t.Attribute(X + "Key") == "NoteCardTemplate");
        XElement group = template.Descendants(Xaml + "VisualStateGroup").Single(g => (string?)g.Attribute(X + "Name") == "ColorStyleStates");
        var states = group.Elements(Xaml + "VisualState").ToList();

        Assert.Equal(["BackgroundStyle", "BarStyle", "FillStyle"], states.Select(s => (string?)s.Attribute(X + "Name")));
        Assert.Empty(states[0].Descendants(Xaml + "Setter"));
        var bar = Assert.Single(states[1].Descendants(Xaml + "Setter"));
        Assert.Equal("ColorTint.Visibility", (string?)bar.Attribute("Target"));
        Assert.Equal("Collapsed", (string?)bar.Attribute("Value"));

        // No style-specific paint anywhere: the palette, high contrast's included, is #150's.
        Assert.DoesNotContain("Style", string.Concat(XDocument.Load(SourcePath("src", "Noto.UI", "Themes", "Colors.xaml")).Descendants()
            .Select(e => (string?)e.Attribute(X + "Key")).Where(k => k is not null && k.StartsWith("Note", StringComparison.Ordinal))), StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_note_colour_of_random_is_the_default_and_the_one_creation_path_resolves_it_against_the_newest_note()
    {
        // #341 (J24): Random is stored by name and is the default; None stays the empty string (#245).
        string keys = Code(SourcePath("src", "Noto.Core", "Settings", "SettingKeys.cs"));
        Assert.Contains("new(\"appearance.new-note-color\", NewNoteColour.Random, NewNoteColour.IsValidSetting);", keys, StringComparison.Ordinal);
        string pick = Code(SourcePath("src", "Noto.Core", "Notes", "NewNoteColour.cs"));
        Assert.Contains("public const string Random = \"random\";", pick, StringComparison.Ordinal);
        Assert.Contains("public const string None = \"\";", pick, StringComparison.Ordinal);

        // The session reads the newest note's colour from the folder it has open and hands the command a palette key.
        string session = Code(SourcePath("src", "Noto.UseCases", "Workspace", "NoteStackSession.cs"));
        Assert.Contains("string? previous = _notes.MaxBy(note => note.CreatedAt)?.ColorKey;", session, StringComparison.Ordinal);
        Assert.Contains("string colorSetting = NewNoteColour.None)", session, StringComparison.Ordinal);
        Assert.Contains("internal string NewNoteColor { get; set; } = NewNoteColour.Random;", Main, StringComparison.Ordinal);

        // What it does with a real Ctrl+N: Invoke-Settings.ps1 case 30.
        string harness = File.ReadAllText(SourcePath("tools", "validation", "Invoke-Settings.ps1"));
        Assert.Contains("if (Want 30) {", harness, StringComparison.Ordinal);
        Assert.Contains("'30 Random: 8 new notes each store a colour from note1 to note6, at least 3 colours, no two in a row the same'", harness, StringComparison.Ordinal);
        Assert.Contains("'30 None (stored as the empty string): 3 new notes store no colour (NULL)'", harness, StringComparison.Ordinal);
    }

    [Fact]
    public void The_fill_style_shows_the_colours_fill_as_the_whole_card_with_a_veil_for_the_pointer_and_no_marker()
    {
        // 2026-12-02: FillStyle collapses the tint and the marker and shows the fill and the veil; each colour state
        // names its own fill; the pointer states set the veil, which only FillStyle shows (the card's own hover fill is
        // hidden by the fill). The fill and the veil sit under the content, over the tint.
        XElement template = NoteRow.Descendants(Xaml + "ControlTemplate").Single(t => (string?)t.Attribute(X + "Key") == "NoteCardTemplate");
        XElement style = template.Descendants(Xaml + "VisualStateGroup").Single(g => (string?)g.Attribute(X + "Name") == "ColorStyleStates")
            .Elements(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == "FillStyle");
        var fill = style.Descendants(Xaml + "Setter").ToDictionary(s => (string)s.Attribute("Target")!, s => (string)s.Attribute("Value")!);

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["ColorTint.Visibility"] = "Collapsed",
                ["ColorMarker.Visibility"] = "Collapsed",
                ["ColorFill.Visibility"] = "Visible",
                ["StateVeil.Visibility"] = "Visible",
            },
            fill);

        XElement colours = template.Descendants(Xaml + "VisualStateGroup").Single(g => (string?)g.Attribute(X + "Name") == "ColorStates");

        for (int n = 1; n <= 6; n++)
        {
            var setters = colours.Elements(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == $"Note{n}")
                .Descendants(Xaml + "Setter").ToDictionary(s => (string)s.Attribute("Target")!, s => (string)s.Attribute("Value")!);
            Assert.Equal($"{{ThemeResource Note{n}FillBrush}}", setters["ColorFill.Background"]);
        }

        foreach (string state in new[] { "PointerOver", "Pressed" })
        {
            var setters = template.Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == state)
                .Descendants(Xaml + "Setter").ToDictionary(s => (string)s.Attribute("Target")!, s => (string)s.Attribute("Value")!);
            Assert.Equal("{ThemeResource NoteFillHoverBrush}", setters["StateVeil.Background"]);
        }

        // Hidden until FillStyle shows them, so the other two styles draw exactly as before; and under the content.
        XElement root = template.Descendants(Xaml + "Grid").Single(g => (string?)g.Attribute(X + "Name") == "Root");
        Assert.Equal("Collapsed", (string?)root.Elements(Xaml + "Border").Single(b => (string?)b.Attribute(X + "Name") == "ColorFill").Attribute("Visibility"));
        Assert.Equal("Collapsed", (string?)root.Elements(Xaml + "Border").Single(b => (string?)b.Attribute(X + "Name") == "StateVeil").Attribute("Visibility"));
        var order = root.Elements().Select(e => (string?)e.Attribute(X + "Name")).ToList();
        Assert.True(order.IndexOf("ColorTint") < order.IndexOf("ColorFill") && order.IndexOf("ColorFill") < order.IndexOf("StateVeil") && order.IndexOf("StateVeil") < order.IndexOf("Content"));
    }

    [Fact]
    public void The_editor_is_the_cards_effective_colour_from_one_brush_in_every_state_it_is_filled_in()
    {
        string surface = Code(Path.Join(Windows, "NoteEditorHost.Surface.cs"));
        string host = Code(Path.Join(Windows, "NoteEditorHost.xaml.cs"));

        // One brush, the editor's background and every fill state of the control (hover, focus), so no state paints
        // the plain card fill over the card's colour; its colour is Core's NoteSurface over the theme's own brushes.
        Assert.Contains("private readonly SolidColorBrush _surface = new();", surface, StringComparison.Ordinal);
        Assert.Contains("\"TextControlBackground\", \"TextControlBackgroundPointerOver\", \"TextControlBackgroundFocused\"", surface, StringComparison.Ordinal);
        Assert.Contains("NoteEditor.Background = _surface;", surface, StringComparison.Ordinal);
        Assert.Contains("NoteSurface.Of(_colorStyle, card, tint, fill)", surface, StringComparison.Ordinal);
        Assert.Matches(@"AttachPictureCopy\(\);\s*InitSurface\(\);", host);

        // Hidden markup is drawn in the surface's colour (ADR-017), which is the editor's background.
        Assert.Contains("Surface: ColorOf(NoteEditor.Background),", host, StringComparison.Ordinal);

        // Set before the note is styled when it loads, and again on every restyle (a theme switch, a theme's colours),
        // when its colour changes and when the style does.
        Assert.Matches(@"_ = ApplySurface\(\);\s*long started = Stopwatch\.GetTimestamp\(\);", host);
        Assert.Matches(@"private void RestyleAll\(\)\s*\{\s*if \(Note is null\)\s*\{\s*return;\s*\}[^}]*?ApplySurface\(\);", host);
        Assert.Contains("host.ShowColor(card.ColorKey, _noteColorStyle);", Body(Main, "AttachEditor"), StringComparison.Ordinal);
        Assert.Contains("_editor.ShowColor(colorKey, _noteColorStyle);", Body(Main, "ColorCard"), StringComparison.Ordinal);
        Assert.Contains("_editor.ShowColor(editingCard.ColorKey, style);", Body(Main, "ApplyNoteColorStyle"), StringComparison.Ordinal);

        // The probes are the theme's own brushes, for the host's theme, never drawn.
        XDocument xaml = XDocument.Load(Path.Join(Windows, "NoteEditorHost.xaml"));
        XElement probes = xaml.Descendants(Xaml + "Grid").Single(g => (string?)g.Attribute(X + "Name") == "SurfaceProbes");
        Assert.Equal("Collapsed", (string?)probes.Attribute("Visibility"));
        var backgrounds = probes.Elements(Xaml + "Border").ToDictionary(b => (string)b.Attribute(X + "Name")!, b => (string)b.Attribute("Background")!);
        Assert.Equal("{ThemeResource SurfaceCardBrush}", backgrounds["ProbeCard"]);

        for (int n = 1; n <= 6; n++)
        {
            Assert.Equal($"{{ThemeResource Note{n}TintBrush}}", backgrounds[$"ProbeTint{n}"]);
            Assert.Equal($"{{ThemeResource Note{n}FillBrush}}", backgrounds[$"ProbeFill{n}"]);
        }
    }

    [Fact]
    public void The_colour_style_is_applied_live_to_every_card_and_never_changes_what_is_said()
    {
        Assert.Matches(@"public static string StateOf\(NoteColorStyle style\) => style switch\s*\{\s*NoteColorStyle\.Bar => ""BarStyle"",\s*NoteColorStyle\.Fill => ""FillStyle"",\s*_ => ""BackgroundStyle"",\s*\};", Palette);

        // Every realised card at once, without rebuilding the list, and every card realised later.
        string apply = Body(Main, "ApplyNoteColorStyle");
        Assert.Contains("_noteColorStyle = style;", apply, StringComparison.Ordinal);
        Assert.Contains("VisualStateManager.GoToState(container, NotePalette.StateOf(style), useTransitions: false);", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("Notes.Clear", apply, StringComparison.Ordinal);
        Assert.Contains("VisualStateManager.GoToState(args.ItemContainer, NotePalette.StateOf(_noteColorStyle), useTransitions: false);", Body(Main, "OnRowContainerContentChanging"), StringComparison.Ordinal);

        // From the first frame, and whenever the setting changes.
        string app = Code(Path.Join(Windows, "App.xaml.cs"));
        Assert.Contains("main.ApplyNoteColorStyle(preferences.NoteColorStyle);", app, StringComparison.Ordinal);
        Assert.Contains("_main.ApplyNoteColorStyle(preferences.NoteColorStyle);", Body(app, "OnSettingChanged"), StringComparison.Ordinal);

        // The colour's name is the card's help text in both styles: what is said does not know the style.
        Assert.DoesNotContain("NoteColorStyle", Card, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_offers_background_bar_and_fill_named_for_assistive_technology()
    {
        XDocument page = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));
        XElement box = page.Descendants(Xaml + "ComboBox").Single(e => (string?)e.Attribute(X + "Name") == "NoteColorStyleSetting");

        Assert.Equal("Note colour style", (string?)box.Attribute("AutomationProperties.Name"));
        Assert.Equal("OnNoteColorStyleChanged", (string?)box.Attribute("SelectionChanged"));
        Assert.Equal(Enum.GetNames<Noto.Core.Notes.NoteColorStyle>(), box.Elements(Xaml + "ComboBoxItem").Select(i => (string?)i.Attribute("Tag")));

        // In the Appearance group, right after the mode and the theme file (#269).
        var names = page.Descendants(Xaml + "ComboBox").Select(e => (string?)e.Attribute(X + "Name")).ToList();
        Assert.Equal(names.IndexOf("ThemeSetting") + 1, names.IndexOf("ThemeFileSetting"));
        Assert.Equal(names.IndexOf("ThemeFileSetting") + 1, names.IndexOf("NoteColorStyleSetting"));

        string code = Code(Path.Join(Windows, "SettingsPage.xaml.cs"));
        Assert.Contains("Select(NoteColorStyleSetting, preferences.NoteColorStyle.ToString());", code, StringComparison.Ordinal);
        Assert.Contains("Write(p => NoteColorStyleSetting.SelectedItem is not null && p.SetNoteColorStyle(Selected<NoteColorStyle>(NoteColorStyleSetting)));", code, StringComparison.Ordinal);
    }

    [Fact]
    public void New_note_colour_is_a_settings_row_by_the_palette_names_applied_live_by_every_creation_path()
    {
        // #245, #341 (J24): Random (the default), None, then the six by the palette's own keys and names, in shortcut order, after the colour style.
        XDocument page = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));
        XElement box = page.Descendants(Xaml + "ComboBox").Single(e => (string?)e.Attribute(X + "Name") == "NewNoteColorSetting");
        var items = box.Elements(Xaml + "ComboBoxItem").ToList();

        Assert.Equal("New note colour", (string?)box.Attribute("AutomationProperties.Name"));
        Assert.NotNull(box.Attribute("AutomationProperties.HelpText"));
        Assert.Equal("OnNewNoteColorChanged", (string?)box.Attribute("SelectionChanged"));
        Assert.Equal(["Random", "None", "Yellow", "Green", "Blue", "Purple", "Pink", "Grey"], items.Select(i => (string?)i.Attribute("Content")));
        Assert.Equal(Noto.Core.Notes.NewNoteColour.Random, (string?)items[0].Attribute("Tag"));
        Assert.Equal(Noto.Core.Notes.NewNoteColour.None, (string?)items[1].Attribute("Tag"));
        Assert.Equal(Noto.Core.Notes.NoteColor.Keys, items.Skip(2).Select(i => (string?)i.Attribute("Tag")));
        Assert.Equal(Regex.Matches(Palette, @"\(""note\d"", ""(\w+)""\)").Select(m => m.Groups[1].Value), items.Skip(2).Select(i => (string?)i.Attribute("Content")));

        var names = page.Descendants(Xaml + "ComboBox").Select(e => (string?)e.Attribute(X + "Name")).ToList();
        Assert.Equal(names.IndexOf("NoteColorStyleSetting") + 1, names.IndexOf("NewNoteColorSetting"));

        string code = Code(Path.Join(Windows, "SettingsPage.xaml.cs"));
        Assert.Contains("NewNoteColorSetting.SelectedItem = NewNoteColorSetting.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (i.Tag as string ?? NewNoteColour.None) == preferences.NewNoteColor);", Body(code, "ShowStored"), StringComparison.Ordinal);
        Assert.Contains("Write(p => NewNoteColorSetting.SelectedItem is ComboBoxItem item && p.SetNewNoteColor(item.Tag as string));", code, StringComparison.Ordinal);

        // From the first frame and whenever it changes; the one creation path (Ctrl+N, the + button, the card menu, the
        // new-note and clipboard shortcuts, a link) passes it on, through the session, to the command.
        string app = Code(Path.Join(Windows, "App.xaml.cs"));
        Assert.Contains("NewNoteColor = preferences.NewNoteColor,", app, StringComparison.Ordinal);
        Assert.Contains("_main.NewNoteColor = preferences.NewNoteColor;", Body(app, "OnSettingChanged"), StringComparison.Ordinal);
        Assert.Contains("_stack.Create(NewNotePlacement, selected, content, NewNoteMode, NewNoteColor);", Body(Main, "CreateNoteInOpenFolder"), StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(string.Join('\n', Directory.EnumerateFiles(Windows, "*.cs").Select(Code)), @"_stack\.Create\("));
        Assert.Contains("new CreateNote(folder, content, placement, selected, mode, colorKey)", Code(SourcePath("src", "Noto.UseCases", "Workspace", "NoteStackSession.cs")), StringComparison.Ordinal);
        Assert.Contains("string? colorKey = NewNoteColour.Pick(colorSetting, previous, _random());", Code(SourcePath("src", "Noto.UseCases", "Workspace", "NoteStackSession.cs")), StringComparison.Ordinal);
        Assert.Contains("ColorKey = NoteColor.IsValid(command.ColorKey) ? command.ColorKey : null,", Code(SourcePath("src", "Noto.UseCases", "Notes", "CreateNote.cs")), StringComparison.Ordinal);

        // An import never creates through CreateNote, so it keeps the colour it brings.
        Assert.DoesNotContain("CreateNote", Code(SourcePath("src", "Noto.Infrastructure", "Portability", "MarkdownImporter.cs")), StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- helpers

    private static int Index(string text, string value)
    {
        int index = text.IndexOf(value, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Not found: {value}");
        return index;
    }

    private static string Code(string path) => File.ReadAllText(path);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"\n    (private|internal|public)( static)? [\w?<>,()\s]+ {method}\(");
        Assert.True(declaration.Success, $"Not found: {method}");
        int open = source.IndexOf('{', declaration.Index);
        int depth = 0;

        for (int i = open; i < source.Length; i++)
        {
            depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;

            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"Unbalanced body for {method}");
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
