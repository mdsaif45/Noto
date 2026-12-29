using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The welcome's wiring (ADR-021), held by the build: decided once at startup from the database's creation and a
/// restore, before the window; opened after the first folder load; ended only by Get started, Skip or Escape, which the
/// composition root records and nothing else does; one surface like the Recycle Bin, named for a screen reader, with one
/// filled action. What it does on a running build is Invoke-Welcome.ps1's.
/// </summary>
public sealed class WelcomeGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string App = Code(Path.Join(Windows, "App.xaml.cs"));
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
    private static readonly string Welcome = Code(Path.Join(Windows, "MainWindow.Welcome.cs"));
    private static readonly string Page = Code(Path.Join(Windows, "WelcomePage.xaml.cs"));
    private static readonly XDocument PageXaml = XDocument.Load(Path.Join(Windows, "WelcomePage.xaml"));

    [Fact]
    public void The_welcome_is_decided_once_after_settings_load_and_before_the_window()
    {
        string launch = Body(App, "OnLaunched");
        int restored = Index(launch, "RestoreOutcome restored = PendingRestore.ApplyIfPending(");
        int created = Index(launch, "created = database.Initialize();");
        int load = Index(launch, "settings.Load();");
        int decide = Index(launch, "bool welcome = onboarding.ShowAtStart(");
        int window = Index(launch, "var main = new MainWindow(");
        int handed = Index(launch, "main.WelcomeAtStart = welcome;");

        Assert.True(restored < created && created < load && load < decide && decide < window && window < handed, $"{restored} {created} {load} {decide} {window} {handed}");
        Assert.Equal(1, Regex.Count(App, @"\.ShowAtStart\("));
        Assert.Matches(@"onboarding\.ShowAtStart\(\s*created,\s*restored == RestoreOutcome\.Applied,\s*\(\) => Onboarding\.HoldsAnything\(folders, notes\)\);", launch);
    }

    [Fact]
    public void Only_the_end_of_the_welcome_is_recorded_and_only_by_the_composition_root()
    {
        string launch = Body(App, "OnLaunched");

        Assert.Contains("main.WelcomeEnded = outcome => _ = outcome == WelcomeState.Completed ? onboarding.Complete() : onboarding.Skip();", launch, StringComparison.Ordinal);
        Assert.Contains("main.WelcomeTour = () => WelcomeTour.For(preferences.HotkeyEnabled ? preferences.HotkeyBinding : null, preferences.SingleClickOpen);", launch, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(App, @"onboarding\.Complete\(\)"));
        Assert.Equal(1, Regex.Count(App, @"onboarding\.Skip\(\)"));
        Assert.DoesNotContain("Onboarding", Main + Welcome + Page, StringComparison.Ordinal);

        // Get started on the last step completes; Skip and Escape skip; nothing else ends it.
        Assert.Matches(@"if \(tour\.IsLast\)\s*\{\s*End\(WelcomeState\.Completed\);\s*return;\s*\}\s*_ = tour\.Next\(\);", Body(Page, "Primary"));
        Assert.Contains("=> End(WelcomeState.Skipped);", Page, StringComparison.Ordinal);
        Assert.Matches(@"if \(e\.Key == VirtualKey\.Escape && WelcomeSurface is \{ \} page\)\s*\{\s*e\.Handled = true;\s*page\.End\(WelcomeState\.Skipped\);", Body(Welcome, "OnWelcomeKeyDown"));
        Assert.Equal(1, Regex.Count(Page, @"End\(WelcomeState\.Completed\)"));
        Assert.Equal(2, Regex.Count(Page + Welcome, @"End\(WelcomeState\.Skipped\)"));
        Assert.Matches(@"CloseWelcome\(\);[\s\S]*WelcomeEnded\?\.Invoke\(outcome\);", Body(Welcome, "OnWelcomeEnded"));
    }

    [Fact]
    public void A_new_workspace_is_given_its_first_folder_as_the_welcome_ends_before_the_end_is_recorded()
    {
        // #415. Whether one is owed is Onboarding's, asked in one place; the folder is made by the command every folder is.
        Assert.Contains(
            "main.FirstFolder = () => onboarding.TakeFirstFolder(() => Onboarding.HoldsAnything(folders, notes)) ? Onboarding.FirstFolderName : null;",
            Body(App, "OnLaunched"),
            StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(App, @"\.TakeFirstFolder\("));
        Assert.Equal(1, Regex.Count(Main + Welcome, @"FirstFolder\?\.Invoke\(\)"));

        // Recorded after: a start that stops between the two finds a folder and owes nothing, never the other way round.
        Assert.Matches(
            @"CloseWelcome\(\);\s*if \(FirstFolder\?\.Invoke\(\) is \{ \} name\)\s*\{\s*OpenFirstFolder\(name\);\s*\}\s*WelcomeEnded\?\.Invoke\(outcome\);",
            Body(Welcome, "OnWelcomeEnded"));

        string first = Body(Welcome, "OpenFirstFolder");
        Assert.Matches(@"if \(!MakeFolder\(name\)\)\s*\{\s*return;\s*\}\s*EnterSelectedFolder\(\);\s*_ = DispatcherQueue\.TryEnqueueGuarded\([^;]*DispatcherQueuePriority\.Low, MoveFocusToNotes\);", first);
        string make = Body(Code(Path.Join(Windows, "MainWindow.Automation.cs")), "MakeFolder");
        Assert.Contains("_commands.Dispatch(new CreateFolder(name))", make, StringComparison.Ordinal);
        Assert.Matches(@"_selectedId = result\.Value\.Value;\s*Refresh\(\);\s*return true;", make);
    }

    [Fact]
    public void Start_with_Windows_is_offered_as_Windows_has_it_and_changed_only_by_the_switch()
    {
        // #415, ADR-015: read as its step is shown, through the one registration Settings uses, and never remembered.
        Assert.Contains("main.LoginStartup = new LoginStartupChoice(() => _login?.State(), SetLoginStartupFromWelcome);", Body(App, "OnLaunched"), StringComparison.Ordinal);
        Assert.Contains("LoginStartupState? startup = step.OffersStartup ? _startup?.State() : null;", Body(Page, "ShowStep"), StringComparison.Ordinal);
        Assert.Matches(@"SetLoginStartup\(on, ""welcome""\);\s*_settingsWindow\?\.Page\.Refresh\(\);", Body(App, "SetLoginStartupFromWelcome"));

        // One call sets it, the switch's own: not Get started, not Skip, not showing the step.
        Assert.Equal(1, Regex.Count(Page, @"_startup\.Set\("));
        Assert.Contains("_startup.Set(requested)", Body(Page, "OnStartupToggled"), StringComparison.Ordinal);
        Assert.Matches(@"if \(_showingStartup \|\| _startup is null\)\s*\{\s*return;", Body(Page, "OnStartupToggled"));
        Assert.Matches(@"_showingStartup = true;\s*WelcomeStartupSwitch\.IsOn = row\.Checked;\s*_showingStartup = false;", Body(Page, "ShowStartup"));

        // Off, and out of sight, until a step that offers it says otherwise.
        Assert.Equal("Collapsed", (string?)Named("WelcomeStartup").Attribute("Visibility"));
        XElement toggle = Named("WelcomeStartupSwitch");
        Assert.Null(toggle.Attribute("IsOn"));
        Assert.Equal("Start Noto with Windows", (string?)toggle.Attribute("AutomationProperties.Name"));
        Assert.Equal("{StaticResource SettingToggleSwitchStyle}", (string?)toggle.Attribute("Style"));
    }

    [Fact]
    public void It_opens_after_the_first_folder_load_and_from_Settings_About_in_the_drawer()
    {
        // Opening the last folder (#193) comes between: a new workspace, the only one with a welcome, has no last folder.
        Assert.Matches(@"Refresh\(\);\s*FocusFoldersAtStart\(\);\s*OpenLastFolderAtStart\(\);\s*OpenWelcomeAtStart\(\);", Body(Main, "OnPaneFirstLoaded"));
        Assert.Matches(@"if \(WelcomeAtStart\)\s*\{\s*WelcomeAtStart = false;\s*OpenWelcome\(\);", Body(Welcome, "OpenWelcomeAtStart"));
        // Settings is a window of its own (#386, ADR-021): its Show tour shows the drawer and opens the tour there; Settings
        // stays open, and nothing returns to it.
        Assert.Contains("window.Page.WelcomeRequested += (_, _) => ShowWelcomeInDrawer();", Body(App, "OpenSettingsWindow"), StringComparison.Ordinal);
        Assert.Matches(@"if \(ActivateFromTray\(Environment\.TickCount, ""welcome""\) != WorkspaceAction\.Dropped\)\s*\{\s*_main\?\.OpenWelcome\(\);", Body(App, "ShowWelcomeInDrawer"));
        Assert.DoesNotContain("Settings", Welcome.Replace("Settings > About", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);

        // About's Show tour asks for the welcome, and nothing else does.
        string settings = Code(Path.Join(Windows, "SettingsPage.xaml.cs"));
        Assert.Contains("private void OnShowWelcomeClick(object sender, RoutedEventArgs e) => WelcomeRequested?.Invoke(this, EventArgs.Empty);", settings, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(settings, @"WelcomeRequested\?\.Invoke"));
        XElement show = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml")).Descendants().Single(e => (string?)e.Attribute(X + "Name") == "ShowWelcomeButton");
        Assert.Equal("OnShowWelcomeClick", (string?)show.Attribute("Click"));

        // Focus comes back where it belongs when what it was on is gone: the note list, the folder list, or the name box
        // of an empty workspace. There is no Settings surface to return to.
        Assert.Matches(@": back == NoteRoot \? NoteList\s*: Folders\.Count > 0 \? FolderList\s*: FolderNameInput;", Body(Welcome, "CloseWelcome"));
        Assert.DoesNotContain("HelpButton", settings, StringComparison.Ordinal);
        Assert.Contains("internal Control PrimaryButton => WelcomeNextButton;", Page, StringComparison.Ordinal);

        // One surface at a time: created on open, removed on close; Search never covers it.
        string open = Body(Welcome, "OpenWelcome");
        Assert.Matches(@"if \(WelcomeSurface is \{ \} open\)\s*\{\s*open\.FocusPrimary\(\);\s*return;", open);
        Assert.Matches(@"UIElement from = RecycleBinSurface is \{ \} bin \? bin\s*: NoteRoot\.Visibility == Visibility\.Visible \? NoteRoot\s*: PaneRoot;", open);
        Assert.Contains("((Panel)page.Parent).Children.Remove(page);", Body(Welcome, "CloseWelcome"), StringComparison.Ordinal);
        Assert.Contains("WelcomeSurface is not null)", Body(Code(Path.Join(Windows, "MainWindow.Search.cs")), "OpenSearch"), StringComparison.Ordinal);
    }

    [Fact]
    public void Enter_is_the_primary_action_and_focus_never_rests_on_a_hidden_Back()
    {
        Assert.Matches(@"if \(e\.Key == VirtualKey\.Enter && !e\.Handled\)\s*\{\s*e\.Handled = true;\s*Primary\(\);", Body(Page, "OnKeyDown"));
        Assert.Matches(@"WelcomeBackButton\.Visibility = tour\.IsFirst \? Visibility\.Collapsed : Visibility\.Visible;", Body(Page, "ShowStep"));
        Assert.Matches(@"if \(tour\.IsFirst\)\s*\{\s*FocusPrimary\(\);", Body(Page, "OnBackClick"));
        Assert.Contains("page.FocusPrimary", Body(Welcome, "OpenWelcome"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_surface_is_named_for_a_screen_reader_with_its_step_in_words_and_its_decoration_raw()
    {
        XElement root = PageXaml.Root!;
        Assert.Equal("WelcomeRoot", (string?)root.Attribute("AutomationProperties.AutomationId"));
        Assert.Equal("Welcome to Noto", (string?)root.Attribute("AutomationProperties.Name"));
        Assert.Contains("new FrameworkElementAutomationPeer(this)", Page, StringComparison.Ordinal);

        Assert.Equal("Level1", (string?)Named("WelcomeTitle").Attribute("AutomationProperties.HeadingLevel"));
        Assert.Equal("Raw", (string?)Named("WelcomeMarks").Attribute("AutomationProperties.AccessibilityView"));
        Assert.Equal("Raw", (string?)Named("WelcomeArt").Attribute("AutomationProperties.AccessibilityView"));
        Assert.Contains("WelcomeProgressText.Text = tour.Progress;", Page, StringComparison.Ordinal);
        Assert.Contains("RaiseNotificationEvent(", Body(Page, "ShowStep"), StringComparison.Ordinal);

        // A step reached by Next or Back is announced; the first, shown with the page, is read as the page is.
        Assert.Matches(@"if \(announce\)\s*\{\s*FrameworkElementAutomationPeer\.FromElement\(this\)\?\.RaiseNotificationEvent\(", Body(Page, "ShowStep"));
        Assert.Contains("ShowStep(announce: false);", Body(Page, "Show"), StringComparison.Ordinal);
        Assert.Contains("ShowStep(announce: true);", Body(Page, "Primary"), StringComparison.Ordinal);
        Assert.Contains("ShowStep(announce: true);", Body(Page, "OnBackClick"), StringComparison.Ordinal);

        // The primary action says what it does, on screen and to a screen reader alike.
        Assert.Matches(@"WelcomeNextButton\.Content = tour\.PrimaryLabel;\s*Microsoft\.UI\.Xaml\.Automation\.AutomationProperties\.SetName\(WelcomeNextButton, tour\.PrimaryLabel\);", Body(Page, "ShowStep"));
        Assert.Contains("$\"{tour.Progress}. {step.Title}. {step.Summary}\"", Body(Page, "ShowStep"), StringComparison.Ordinal);

        foreach (string id in new[] { "WelcomeProgressText", "WelcomeTitle", "WelcomeSummary", "WelcomeLines", "WelcomeSkipButton", "WelcomeBackButton", "WelcomeNextButton" })
        {
            Assert.Equal(id, (string?)Named(id).Attribute("AutomationProperties.AutomationId"));
        }

        Assert.Equal("False", (string?)Named("WelcomeLines").Attribute("IsTabStop"));
    }

    [Fact]
    public void One_filled_action_and_the_buttons_in_reading_order()
    {
        var buttons = PageXaml.Descendants().Where(e => e.Name.LocalName == "Button").ToList();

        Assert.Equal(["WelcomeBackButton", "WelcomeSkipButton", "WelcomeNextButton"], buttons.Select(b => (string?)b.Attribute(X + "Name")));
        Assert.Equal(["0", "2", "3"], buttons.Select(b => (string?)b.Attribute("Grid.Column")));
        Assert.Equal(
            ["{StaticResource SubtleButtonStyle}", "{StaticResource SubtleButtonStyle}", "{StaticResource PrimaryButtonStyle}"],
            buttons.Select(b => (string?)b.Attribute("Style")));
        Assert.Equal("CenteredColumn", Named("WelcomeLayout").Parent!.Name.LocalName); // each step starts at the same place
        Assert.Equal("{StaticResource ReadingWidth}", (string?)Named("WelcomeLayout").Parent!.Attribute("ColumnWidth"));

        // The actions are at the page's foot, outside what scrolls, so Next is in one place on every step.
        Assert.DoesNotContain(buttons, b => b.Ancestors().Any(a => a.Name.LocalName == "ScrollViewer"));

        // A short surface leaves the picture out.
        XElement low = Named("Short");
        Assert.Equal("WelcomeArt.Visibility", (string?)low.Descendants().Single(e => e.Name.LocalName == "Setter").Attribute("Target"));
    }

    private static XElement Named(string name) =>
        PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static int Index(string source, string needle)
    {
        int at = source.IndexOf(needle, StringComparison.Ordinal);
        Assert.True(at >= 0, $"Not found: {needle}");
        return at;
    }

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"(private|internal|public|protected)(?: override)?(?: static)?(?: async)? [\w<>?,\[\]() ]+? {method}(?:<\w+>)?\(");
        Assert.True(declaration.Success, $"Not found: {method}");
        int open = source.IndexOf('{', declaration.Index);
        int depth = 0;

        for (int i = open; i < source.Length; i++)
        {
            depth += source[i] switch { '{' => 1, '}' => -1, _ => 0 };

            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"Unbalanced body for {method}");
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
