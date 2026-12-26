using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;
using static Noto.Windows.Tests.DesignSystemGuardTests;

namespace Noto.Windows.Tests;

/// <summary>
/// Design system v2, slice V3: a view does not draw its own button (delivery section 3.5). Every Button and ToggleButton a
/// view declares, in XAML or in code, names a role style; the roles are the design system's, so a view cannot make a button
/// the system has no word for. Source text only.
/// </summary>
public sealed class DesignReuseGuardTests
{
    /// <summary>The role styles, and the wrappers and aliases that are one of them (the Settings names go when the page moves, V7).</summary>
    private static readonly string[] Roles =
    [
        "PrimaryButtonStyle", "SecondaryButtonStyle", "SubtleButtonStyle", "DestructiveButtonStyle", "IconButtonStyle", "HeaderToggleButtonStyle",
        "CompactButtonStyle", "CardIconButtonStyle", "NewButtonStyle", "FoldPillButtonStyle", "SettingButtonStyle", "SettingSubtleButtonStyle", "SettingDestructiveButtonStyle",
        // The landing's search field (D10): a Secondary button laid out as a field, FolderPane.xaml.
        "SearchFieldButtonStyle",
    ];

    /// <summary>A button a view declares without a role style, and why. Empty: none does.</summary>
    private static readonly (string File, string Name, string Reason)[] Exceptions = [];

    private static readonly string Windows = Path.GetDirectoryName(MainWindowPath)!;

    private static IEnumerable<string> Views => Directory.EnumerateFiles(Windows, "*.xaml").Where(f => !f.EndsWith("App.xaml", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Every_button_in_a_view_names_a_role_style()
    {
        var failures = new List<string>();
        var defined = Directory.EnumerateFiles(Path.Join(DesignSystem, "Styles"), "*.xaml")
            .SelectMany(f => Load(f).Descendants(Xaml + "Style")).Select(KeyOf).OfType<string>().ToHashSet();
        Assert.All(Roles, r => Assert.Contains(r, defined));

        foreach (string file in Views)
        {
            foreach (XElement button in Load(file).Descendants().Where(e => e.Name.LocalName is "Button" or "ToggleButton" && e.Name.Namespace == Xaml))
            {
                string name = (string?)button.Attribute(X + "Name") ?? (string?)button.Attribute("AutomationProperties.Name") ?? "(unnamed)";
                string key = Reference.Match((string?)button.Attribute("Style") ?? string.Empty).Groups[2].Value;

                if (!Roles.Contains(key) && !Exceptions.Any(e => e.File == Path.GetFileName(file) && e.Name == name))
                {
                    failures.Add($"{Path.GetFileName(file)}: {name} has style '{key}'");
                }
            }
        }

        // A button made in code names its role by key from the application's resources, in the same initialiser.
        foreach (string file in Directory.EnumerateFiles(Windows, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            string text = File.ReadAllText(file);
            foreach (Match made in Regex.Matches(text, @"new (?:Controls\.)?(?:Button|ToggleButton)\s*\{(?<body>[^;]*)\};", RegexOptions.Singleline))
            {
                Match style = Regex.Match(made.Groups["body"].Value, @"Style = \(Style\)resources\[""(\w+)""\]");
                if (!style.Success || !Roles.Contains(style.Groups[1].Value))
                {
                    failures.Add($"{Path.GetFileName(file)}: a button made in code without a role style: {made.Value.Split('\n')[0].Trim()}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
        Assert.All(Exceptions, e => Assert.False(string.IsNullOrWhiteSpace(e.Reason)));
    }

    [Fact]
    public void Primary_is_one_per_surface_and_destructive_says_its_verb()
    {
        // D9, BTN-10: one filled action a surface is for, and a destructive button never rests on the red alone (WCAG 1.4.1): its
        // label is a word, and the style is SemiBold (held by Button_roles_take_their_size_and_shape_from_tokens).
        foreach (string file in Views)
        {
            var buttons = Load(file).Descendants(Xaml + "Button").ToList();

            // The New button is a surface's one action as Primary is, so they count together. The folder list has two, never shown
            // together (D10): Create while the name box is open, and the empty state's New folder while it is not
            // (UpdateCreateRow: the empty state is shown only when the box is closed).
            string[] together = Path.GetFileName(file) == "MainWindow.xaml" ? ["CreateButton", "EmptyNewFolderButton"] : [];
            var primaries = buttons.Where(b => (string?)b.Attribute("Style") is "{StaticResource PrimaryButtonStyle}" or "{StaticResource NewButtonStyle}" && !together.Contains((string?)b.Attribute(X + "Name"))).ToList();
            Assert.True(primaries.Count <= 1, $"{Path.GetFileName(file)} has more than one Primary or New button");

            foreach (XElement destructive in buttons.Where(b => (string?)b.Attribute("Style") is "{StaticResource DestructiveButtonStyle}" or "{StaticResource SettingDestructiveButtonStyle}"))
            {
                Assert.Matches(@"^\p{L}+( \p{L}+)*$", (string?)destructive.Attribute("Content") ?? string.Empty);
            }
        }

        var primary = Views.SelectMany(f => Load(f).Descendants(Xaml + "Button")).Where(b => (string?)b.Attribute("Style") == "{StaticResource PrimaryButtonStyle}");
        var destroys = Views.SelectMany(f => Load(f).Descendants(Xaml + "Button")).Where(b => (string?)b.Attribute("Style") is "{StaticResource DestructiveButtonStyle}" or "{StaticResource SettingDestructiveButtonStyle}");
        var makes = Views.SelectMany(f => Load(f).Descendants(Xaml + "Button")).Where(b => (string?)b.Attribute("Style") == "{StaticResource NewButtonStyle}");
        Assert.Equal(["CreateButton"], primary.Select(b => (string)b.Attribute(X + "Name")!).ToArray());
        Assert.Equal(["EmptyNewFolderButton"], makes.Select(b => (string)b.Attribute(X + "Name")!).ToArray());

        // ... and they are never on screen together: the empty state gives way to the name box.
        string main = File.ReadAllText(Path.Join(Windows, "MainWindow.xaml.cs"));
        Assert.Contains("EmptyState.Visibility = IsEmpty && !open ? Visibility.Visible : Visibility.Collapsed;", main, StringComparison.Ordinal);
        Assert.Equal(["BinPurgeButton", "EmptyBinButton", "RemoveThemeButton"], destroys.Select(b => (string)b.Attribute(X + "Name")!).Order().ToArray());
    }
}
