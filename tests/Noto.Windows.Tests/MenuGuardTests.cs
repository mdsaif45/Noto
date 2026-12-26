using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The redesign's menus and dialogs in the source (docs/architecture/responsive-ui-plan.md, phase 5): one look, one builder
/// each, an icon on every row of a menu's own commands, and red only for what deletes. What they look like is the gallery's and
/// Invoke-Visual.ps1's to show.
/// </summary>
public sealed class MenuGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "NotoMenu.cs"))!;
    private static readonly string Styles = Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Styles", "Menus.xaml"))!;
    private static readonly XDocument Menus = XDocument.Load(Path.Join(Styles, "Menus.xaml"));
    private static readonly XDocument Dialogs = XDocument.Load(Path.Join(Styles, "Dialogs.xaml"));
    private static readonly string Builder = File.ReadAllText(Path.Join(Windows, "NotoMenu.cs")).ReplaceLineEndings("\n");
    private static readonly (string File, string Text)[] Sources =
        [.. Directory.EnumerateFiles(Windows, "*.cs").Select(f => (Path.GetFileName(f), File.ReadAllText(f).ReplaceLineEndings("\n")))];

    [Theory]
    [InlineData("MenuFlyoutPresenter")]
    [InlineData("FlyoutPresenter")]
    [InlineData("MenuFlyoutItem")]
    [InlineData("MenuFlyoutSubItem")]
    [InlineData("ToggleMenuFlyoutItem")]
    [InlineData("RadioMenuFlyoutItem")]
    [InlineData("MenuFlyoutSeparator")]
    public void Every_part_of_a_menu_takes_the_look_with_no_key(string type) =>
        Assert.Single(Menus.Root!.Elements(Xaml + "Style"), s => (string?)s.Attribute("TargetType") == type && s.Attribute(X + "Key") is null);

    [Fact]
    public void A_dialog_takes_the_look_with_no_key_and_both_files_are_merged()
    {
        Assert.Single(Dialogs.Root!.Elements(Xaml + "Style"), s => (string?)s.Attribute("TargetType") == "ContentDialog" && s.Attribute(X + "Key") is null);
        string generic = File.ReadAllText(Path.Join(Styles, "..", "Themes", "Generic.xaml"));
        Assert.Contains("ms-appx:///Noto.UI/Styles/Menus.xaml", generic, StringComparison.Ordinal);
        Assert.Contains("ms-appx:///Noto.UI/Styles/Dialogs.xaml", generic, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rows_fill_and_every_ink_on_it_change_together_and_the_focus_ring_is_the_systems()
    {
        foreach (XElement style in Rows())
        {
            string name = NameOf(style);
            bool danger = (string?)style.Attribute(X + "Key") == "MenuItemDangerStyle";
            XElement template = style.Descendants(Xaml + "ControlTemplate").Single();
            string[] inks = [.. template.Descendants().Where(e => e.Name.LocalName is "TextBlock" or "FontIcon" or "ContentPresenter").Select(e => (string)e.Attribute(X + "Name")!)];
            Assert.Contains("TextBlock", inks);
            Assert.Contains("IconContent", inks);

            foreach ((string state, string fill) in new[] { ("PointerOver", "Hover"), ("Pressed", "Pressed") })
            {
                (string Target, string Value)[] setters = SettersOf(template, state);
                Assert.Contains(("LayoutRoot.Background", danger ? $"{{ThemeResource DangerFill{fill}Brush}}" : $"{{ThemeResource Interaction{fill}Brush}}"), setters);
                Assert.All(inks, ink => Assert.True(setters.Contains((ink + ".Foreground", danger ? "{ThemeResource TextOnDangerHoverBrush}" : "{ThemeResource InteractionTextBrush}")), $"{name} {state} {ink}"));
            }

            Assert.All(inks, ink => Assert.True(SettersOf(template, "Disabled").Contains((ink + ".Foreground", "{ThemeResource TextDisabledBrush}")), $"{name} Disabled {ink}"));
            Assert.Equal("True", Setter(style, "UseSystemFocusVisuals"));
        }

        // An open sub-menu's row stays lit: it says where the second panel came from.
        XElement sub = Rows().Single(s => (string?)s.Attribute("TargetType") == "MenuFlyoutSubItem");
        Assert.Equal(SettersOf(sub, "PointerOver"), SettersOf(sub, "SubMenuOpened"));
    }

    [Fact]
    public void The_framework_finds_the_parts_and_states_it_looks_for()
    {
        // Its code goes to these states and reads these parts by name: a misspelt one fails silently, as a tick that never shows.
        foreach (XElement style in Rows())
        {
            string type = (string)style.Attribute("TargetType")!;
            string[] names = [.. style.Descendants().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>()];
            string[] expected =
            [
                "LayoutRoot", "IconRoot", "IconContent", "TextBlock", "CommonStates", "Normal", "PointerOver", "Pressed", "Disabled",
                "PaddingSizeStates", "DefaultPadding", "NarrowPadding",
                .. type switch
                {
                    "MenuFlyoutSubItem" => ["SubItemChevron", "SubMenuOpened", "CheckPlaceholderStates", "NoPlaceholder", "CheckPlaceholder", "IconPlaceholder", "CheckAndIconPlaceholder"],
                    "MenuFlyoutItem" => (string[])["KeyboardAcceleratorTextBlock", "KeyboardAcceleratorTextVisible", "KeyboardAcceleratorTextCollapsed", "CheckPlaceholderStates", "NoPlaceholder", "CheckPlaceholder", "IconPlaceholder", "CheckAndIconPlaceholder"],
                    _ => ["KeyboardAcceleratorTextBlock", "KeyboardAcceleratorTextVisible", "KeyboardAcceleratorTextCollapsed", "CheckGlyph", "CheckStates", "Unchecked", "Checked", "UncheckedWithIcon", "CheckedWithIcon"],
                },
            ];
            Assert.All(expected, n => Assert.True(names.Contains(n), $"{NameOf(style)} has no {n}"));
        }

        string[] dialog = [.. Dialogs.Descendants().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>()];
        Assert.All(
            [
                "Container", "LayoutRoot", "SmokeLayerBackground", "BackgroundElement", "DialogSpace", "ContentScrollViewer", "Title", "Content", "CommandSpace",
                "PrimaryButton", "SecondaryButton", "CloseButton", "DialogShowingStates", "DialogHidden", "DialogShowing", "DialogShowingWithoutSmokeLayer",
                "ButtonsVisibilityStates", "AllVisible", "NoneVisible", "PrimaryVisible", "SecondaryVisible", "CloseVisible", "PrimaryAndSecondaryVisible", "PrimaryAndCloseVisible", "SecondaryAndCloseVisible",
            ],
            n => Assert.Contains(n, dialog));
    }

    [Fact]
    public void Every_menu_and_every_dialog_is_made_in_one_place()
    {
        Assert.Equal(["NotoMenu.cs"], Sources.Where(s => Regex.IsMatch(s.Text, @"new MenuFlyout\b")).Select(s => s.File));

        // Auto is refused when the menu is shown, which ended Noto: a menu with no place of its own is given none.
        Assert.DoesNotContain(Sources, s => Regex.IsMatch(s.Text, @"(?<!cref="")FlyoutPlacementMode\.Auto\b"));
        Assert.Equal(["NotoMenu.cs"], Sources.Where(s => Regex.IsMatch(s.Text, @"new (MenuFlyoutItem|MenuFlyoutSubItem|ToggleMenuFlyoutItem|RadioMenuFlyoutItem)\b")).Select(s => s.File));
        Assert.Equal(["NotoDialog.cs"], Sources.Where(s => s.Text.Contains("new ContentDialog", StringComparison.Ordinal) && !s.Text.Contains("new ContentDialogButton", StringComparison.Ordinal)).Select(s => s.File));

        string dialog = Sources.Single(s => s.File == "NotoDialog.cs").Text;
        Assert.Contains("DefaultButton = ContentDialogButton.Close,", dialog, StringComparison.Ordinal);
        Assert.Contains("CloseButtonText = \"Cancel\",", dialog, StringComparison.Ordinal);
        Assert.Contains("RequestedTheme = over.ActualTheme,", dialog, StringComparison.Ordinal);
        Assert.Contains("return await dialog.ShowAsync() == ContentDialogResult.Primary;", dialog, StringComparison.Ordinal);

        // The menu's scroll bar is Noto's, and its theme the drawer's.
        Assert.Contains("new MenuFlyout().Themed();", Builder, StringComparison.Ordinal);
        Assert.Contains("ScrollBars.Watch(menu);", Builder, StringComparison.Ordinal);
    }

    [Fact]
    public void Red_is_for_what_deletes_and_for_nothing_else()
    {
        string[] red = [.. Sources.Where(s => s.File != "NotoMenu.cs").SelectMany(s => Regex.Matches(s.Text, @"Danger\(MenuItem\(""([^""]+)""").Select(m => m.Groups[1].Value)).Order()];
        Assert.Equal(["Delete", "Delete permanently", "Empty the Recycle Bin", "Move to the Recycle Bin"], red);

        // And none of those rows is added without it.
        string all = string.Join('\n', Sources.Select(s => s.Text));
        Assert.All(red, name => Assert.Equal(Regex.Count(all, $@"Danger\(MenuItem\(""{name}"""), Regex.Count(all, $@"MenuItem\(""{name}""")));
    }

    [Fact]
    public void Every_command_in_a_menu_has_an_icon()
    {
        // A row that only says there is nothing to choose is no command. A sub-menu's plain words (Reorder's four moves, a mode, a sort) have none: the row that opened it has it.
        var bare = Sources
            .SelectMany(s => Regex.Matches(s.Text, @"(?:menu\.Items|items)\.Add\((MenuItem\(""[^""]+"")[^\n]*").Where(m => !m.Value.Contains("enabled: false", StringComparison.Ordinal)).Select(m => $"{s.File}: {m.Groups[1].Value}"))
            .ToList();
        Assert.True(bare.Count == 0, "A row with no icon: " + string.Join(", ", bare));

        IEnumerable<XElement> declared = XDocument.Load(Path.Join(Windows, "MainWindow.xaml")).Descendants(Xaml + "MenuFlyoutItem").ToList();
        Assert.NotEmpty(declared);
        Assert.All(declared, item => Assert.NotNull(item.Element(Xaml + "MenuFlyoutItem.Icon")));
    }

    [Fact]
    public void A_dialogs_buttons_stack_when_they_do_not_fit_and_it_is_never_wider_than_its_window()
    {
        XElement panel = Dialogs.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "CommandSpace");
        Assert.Equal("DialogButtons", panel.Name.LocalName);
        Assert.Equal(["CloseButton", "SecondaryButton", "PrimaryButton"], panel.Elements().Select(e => (string?)e.Attribute(X + "Name")));

        XElement box = Dialogs.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "BackgroundElement");
        Assert.Null(box.Attribute("MinWidth"));
        Assert.Equal("{StaticResource DialogMaxWidth}", (string?)box.Attribute("MaxWidth"));

        // Enter presses Cancel, and the fill stays on what will happen: the framework would paint its default button instead.
        Assert.DoesNotContain(Dialogs.Descendants(), e => ((string?)e.Attribute(X + "Name"))?.EndsWith("AsDefaultButton", StringComparison.Ordinal) == true);
    }

    private static List<XElement> Rows() => [.. Menus.Root!.Elements(Xaml + "Style").Where(s => ((string?)s.Attribute("TargetType"))?.EndsWith("Item", StringComparison.Ordinal) == true)];

    private static string NameOf(XElement style) => (string?)style.Attribute(X + "Key") ?? (string)style.Attribute("TargetType")!;

    private static string? Setter(XElement style, string property) =>
        (string?)style.Elements(Xaml + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == property)?.Attribute("Value");

    private static (string Target, string Value)[] SettersOf(XElement within, string state) =>
        [.. within.Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == state).Descendants(Xaml + "Setter").Select(s => ((string)s.Attribute("Target")!, (string)s.Attribute("Value")!))];

    private static string SourcePath(params string[] parts)
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            string path = Path.Join([folder.FullName, .. parts]);
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException(Path.Join(parts));
    }
}
