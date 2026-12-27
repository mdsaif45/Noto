using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Activation;
using Noto.Core.Editing;
using Noto.Core.Images;
using Noto.Core.Links;
using Noto.Core.Notes;
using Noto.Core.Portability;
using Noto.Core.Workspace;
using Noto.Platform.Windows;
using Noto.UI.Controls;
using Noto.UI.Layout;
using Noto.UseCases.Workspace;

namespace Noto;

/// <summary>
/// What the settings surface may change, and the one way it changes each (Slice 1).
/// </summary>
/// <param name="Portability">Backup, restore, export and import (ADR-020): the Data rows run each through it.</param>
/// <param name="Preferences">Every stored preference: read here, written only through its typed setter.</param>
/// <param name="LoginState">Start with Windows, read from Windows itself (#94); <see langword="null"/> when unavailable.</param>
/// <param name="SetLogin">Turns Start with Windows on or off through the same registration the tray uses; returns what Windows has after.</param>
/// <param name="OpenDataFolder">Opens the data folder in Explorer; whether the shell accepted it.</param>
/// <param name="LogsExist">Whether Noto's logs folder is there yet; it is made when the log first writes, never by Settings.</param>
/// <param name="OpenLogsFolder">Opens the logs folder in Explorer; whether the shell accepted it. A folder that is not there is refused, never created.</param>
/// <param name="OpenStartupApps">Opens Windows Settings' Startup apps page; whether the shell accepted it.</param>
/// <param name="RebindHotkey">Rebinds a global hotkey through its owner, in the safe order; how it ended and what to announce.</param>
/// <param name="SuspendHotkey">Has the hotkeys' owner ignore Noto's chords (true) or act on them again (false) while the recorder listens.</param>
/// <param name="ObserveRecorderKeys">Reports, until disposed, each chord pressed while Noto is in front that another application holds, which never reaches the page; <see langword="null"/> when that is unavailable.</param>
/// <param name="Themes">The installed theme files (#269): listed, installed, revealed and removed from Appearance's Theme row.</param>
internal sealed record SettingsContext(
    DataPortability Portability,
    WorkspacePreferences Preferences,
    Func<LoginStartupState?> LoginState,
    Func<bool, LoginStartupState?> SetLogin,
    Func<bool> OpenDataFolder,
    Func<bool> LogsExist,
    Func<bool> OpenLogsFolder,
    Func<bool> OpenStartupApps,
    Func<GlobalAction, HotkeyChord, (HotkeyRebindOutcome Outcome, string Message)> RebindHotkey,
    Action<bool> SuspendHotkey,
    Func<GlobalAction, Action<int, HotkeyModifiers>, IDisposable?> ObserveRecorderKeys,
    ThemeColors Themes);

/// <summary>
/// The settings content (Slice 1), the page of the Settings window (#386): shows each preference as it is stored, and writes a change through its one path.
/// </summary>
/// <remarks>
/// <para>
/// <b>It applies nothing itself.</b> A stored preference is written through <see cref="WorkspacePreferences"/>; the
/// store announces the change, and the part of Noto that owns it (the window, the dock, the hotkey) applies it. Start
/// with Windows is not a stored preference at all: it is Windows' own registration, read and set through the same
/// path the tray uses, so there is no second copy of it to disagree.
/// </para>
/// <para>
/// A value that could not be kept is reported and the page shows what is stored again; nothing on screen claims a
/// setting that is not in effect.
/// </para>
/// </remarks>
public sealed partial class SettingsPage : UserControl
{
    private const string NotSaved = "That setting could not be saved, so it is unchanged.";

    private const string BackupFolderUnavailable =
        "The last automatic backup couldn't be saved in the backup folder, so it was saved in Noto's data folder. Check that the folder is there and can be written to, or choose another.";

    private SettingsContext? _context;

    // True while the page shows stored values, so the change events that raises are not taken as the user's.
    private bool _showing;

    // True while a shortcut recorder listens for a chord.
    private bool _recording;

    // The shortcut the listening recorder is for (F17: show/hide or new note).
    private GlobalAction _recordingAction;

    // The chords observed below every application's shortcuts while recording; null when not recording, or unavailable.
    private IDisposable? _recorderKeys;

    public SettingsPage()
    {
        InitializeComponent();
        ShowAbout();
        SettingsNav.SelectedIndex = 0;
    }

    /// <summary>The user asked for the welcome tour (ADR-021): About's Show tour.</summary>
    public event EventHandler? WelcomeRequested;

    /// <summary>Shows every setting as it is stored now.</summary>
    internal void Show(SettingsContext context, IReadOnlyDictionary<GlobalAction, string?> hotkeyMessages)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        ArgumentNullException.ThrowIfNull(hotkeyMessages);
        ShowStored();
        _ = ShowThemes();
        foreach (GlobalAction action in Enum.GetValues<GlobalAction>())
        {
            ShowHotkeyMessage(action, hotkeyMessages.GetValueOrDefault(action));
        }

        // #233: the last automatic backup could not go to the chosen folder, which is still the one chosen.
        string folder = context.Preferences.BackupFolder;
        ShowNotice(folder.Length > 0 && context.Portability.UnavailableBackupFolder == folder ? BackupFolderUnavailable : null);
    }

    /// <summary>The page shown: General, Sidebar, Appearance, Editor, Shortcuts, Data or About.</summary>
    internal string CurrentPage => SettingsNav.SelectedItem is ListViewItem { Tag: string name } ? name : "General";

    /// <summary>Shows a page by its name (<see cref="CurrentPage"/>); General when there is none of that name.</summary>
    internal void SelectPage(string name) =>
        SettingsNav.SelectedItem = SettingsNav.Items.OfType<ListViewItem>().FirstOrDefault(i => (string)i.Tag == name) ?? SettingsNav.Items[0];

    // Each page's panel, named for its list item's tag and "Page".
    private FrameworkElement[] Pages => [GeneralPage, SidebarPage, AppearancePage, EditorPage, ShortcutsPage, DataPage, AboutPage];

    /// <summary>Only the selected page's panel is shown, from its top.</summary>
    private void OnPageSelected(object sender, SelectionChangedEventArgs e)
    {
        string shown = CurrentPage + "Page";

        foreach (FrameworkElement panel in Pages)
        {
            panel.Visibility = panel.Name == shown ? Visibility.Visible : Visibility.Collapsed;
        }

        _ = SettingsScroll.ChangeView(null, 0, null, disableAnimation: true);

        SettingsPageTitle.Text = CurrentPage;
        SettingsPageText.Text = CurrentPage;
        SettingsPageIcon.Glyph = (SettingsNav.SelectedItem as PaneRow)?.Glyph ?? string.Empty;
        AutomationProperties.SetName(SettingsPageButton, $"Settings page: {CurrentPage}");
    }

    /// <summary>
    /// The window went between the pane and the button (the redesign, phase 6): the keyboard, on the one that is going, moves to the one
    /// that takes its place. Anywhere else it stays where it is.
    /// </summary>
    private void OnLayoutChanged(object? sender, EventArgs e)
    {
        bool wide = SettingsAdaptive.LayoutClass == LayoutClass.Wide;
        Trace.WriteLine($"Noto.Settings layout={SettingsAdaptive.LayoutClass}");

        if (XamlRoot is not null && FocusManager.GetFocusedElement(XamlRoot) is DependencyObject focused
            && (wide ? ReferenceEquals(focused, SettingsPageButton) : focused is PaneRow))
        {
            _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FocusFirst);
        }
    }

    /// <summary>The pages as a menu under the button, the one shown ticked; choosing one is choosing it in the list.</summary>
    private void OnPageButtonClick(object sender, RoutedEventArgs e)
    {
        MenuFlyout menu = NotoMenu.Create(FlyoutPlacementMode.BottomEdgeAlignedLeft);

        foreach (PaneRow page in SettingsNav.Items.OfType<PaneRow>())
        {
            var name = (string)page.Tag;
            RadioMenuFlyoutItem row = NotoMenu.Choice(name, "SettingsPages", name == CurrentPage, () => SelectPage(name));
            row.Icon = new FontIcon { Glyph = page.Glyph };
            menu.Items.Add(row);
        }

        menu.ShowAt(SettingsPageButton);
    }

    // A page chosen with the pointer takes focus to its first control. By the arrow keys it stays in the list, so the
    // next arrow moves on to the next page; Tab then goes into the page.
    private void OnNavTapped(object sender, TappedRoutedEventArgs e) =>
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FocusPage);

    private void FocusPage()
    {
        if (FocusManager.FindFirstFocusableElement(Pages.First(p => p.Visibility == Visibility.Visible)) is Control first)
        {
            _ = first.Focus(FocusState.Programmatic);
        }
    }

    /// <summary>
    /// Puts keyboard focus on the page list's selected entry, from which the arrow keys change page and Tab enters it; in a narrow
    /// window, on the button that names the page.
    /// </summary>
    internal void FocusFirst()
    {
        if (SettingsPageButton.Visibility == Visibility.Visible)
        {
            _ = SettingsPageButton.Focus(FocusState.Programmatic);
            return;
        }

        if (SettingsNav.ContainerFromItem(SettingsNav.SelectedItem) is Control selected)
        {
            _ = selected.Focus(FocusState.Programmatic);
        }
    }

    /// <summary>
    /// The page is one element in UI Automation, SettingsRoot, named Settings, holding its controls. A UserControl has
    /// no automation peer of its own and a panel never has one, so without this the page's identity is invisible
    /// (measured on the frozen Release build: the id on the inner grid was absent from the tree).
    /// </summary>
    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer(this);

    /// <summary>Why a global shortcut is not active, or <see langword="null"/> when it is (or is off by choice).</summary>
    internal void ShowHotkeyMessage(GlobalAction action, string? message)
    {
        TextBlock line = action switch
        {
            GlobalAction.NewNote => NewNoteHotkeyMessage,
            GlobalAction.NoteFromClipboard => ClipboardNoteHotkeyMessage,
            GlobalAction.Search => SearchHotkeyMessage,
            GlobalAction.ChangeSide => ChangeSideHotkeyMessage,
            GlobalAction.KeepOpen => KeepOpenHotkeyMessage,
            _ => HotkeyMessage,
        };
        line.Text = message ?? string.Empty;
        line.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // Each global shortcut's controls (F17): its recorder and the line that tells each step of recording.
    private Button RecorderOf(GlobalAction action) => action switch
    {
        GlobalAction.NewNote => NewNoteHotkeyRecorder,
        GlobalAction.NoteFromClipboard => ClipboardNoteHotkeyRecorder,
        GlobalAction.Search => SearchHotkeyRecorder,
        GlobalAction.ChangeSide => ChangeSideHotkeyRecorder,
        GlobalAction.KeepOpen => KeepOpenHotkeyRecorder,
        _ => HotkeyRecorder,
    };

    private TextBlock RecorderStatusOf(GlobalAction action) => action switch
    {
        GlobalAction.NewNote => NewNoteHotkeyRecorderStatus,
        GlobalAction.NoteFromClipboard => ClipboardNoteHotkeyRecorderStatus,
        GlobalAction.Search => SearchHotkeyRecorderStatus,
        GlobalAction.ChangeSide => ChangeSideHotkeyRecorderStatus,
        GlobalAction.KeepOpen => KeepOpenHotkeyRecorderStatus,
        _ => HotkeyRecorderStatus,
    };

    private void ShowStored()
    {
        if (_context is null)
        {
            return;
        }

        _showing = true;

        try
        {
            WorkspacePreferences preferences = _context.Preferences;

            Select(SideSetting, preferences.Edge.ToString());
            Select(EscapeSetting, preferences.Escape.ToString());
            Select(NewNotePlacementSetting, preferences.NewNotePlacement.ToString());
            Select(ThemeSetting, preferences.Theme.ToString());
            Select(NewNoteModeSetting, preferences.NewNoteMode.ToString());
            Select(NoteColorStyleSetting, preferences.NoteColorStyle.ToString());
            NewNoteColorSetting.SelectedItem = NewNoteColorSetting.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (i.Tag as string ?? NewNoteColour.None) == preferences.NewNoteColor);
            ColorChipsSetting.IsOn = preferences.ColorChips;
            NoteFontSetting.SelectedItem = NoteFontSetting.Items.OfType<ComboBoxItem>().FirstOrDefault(i => FontOf(i) == preferences.NoteFont);
            Select(NoteSizeSetting, preferences.NoteSize.ToString(CultureInfo.InvariantCulture));
            Select(LineHeightSetting, preferences.LineHeight.ToString());
            Select(ParagraphSpacingSetting, preferences.ParagraphSpacing.ToString());
            HideOnDeactivationSetting.IsOn = preferences.HideOnDeactivation;
            SingleClickSetting.IsOn = preferences.SingleClickOpen;
            CtrlEnterHidesSetting.IsOn = preferences.CtrlEnterHides;
            HotSideSetting.IsOn = preferences.HotSide;
            DragRevealSetting.IsOn = preferences.DragReveal;
            Select(OpenBarSetting, preferences.OpenBar.ToString());
            OpenBarDropSetting.IsOn = preferences.OpenBarDrop;
            NotificationIconSetting.IsOn = preferences.NotificationIcon;
            OpenLastFolderSetting.IsOn = preferences.OpenLastFolder;
            AskFolderSetting.IsOn = preferences.AskFolder;
            AutomaticBackupSetting.IsOn = preferences.AutomaticBackups;
            Select(BackupFrequencySetting, preferences.BackupFrequency.ToString());
            BackupFrequencySetting.IsEnabled = preferences.AutomaticBackups;
            ShowBackupFolder(preferences.BackupFolder);
            Select(FormatToolbarSetting, preferences.FormatToolbar.ToString());
            Select(FileLinksSetting, preferences.FileLinks.ToString());
            Select(ColorCopyFormatSetting, preferences.ColorCopyFormat.ToString());
            Select(PictureDropSetting, preferences.PictureDrop.ToString());
            Select(TextFileDropSetting, preferences.TextFileDrop.ToString());
            RecycleImportedFilesSetting.IsOn = preferences.RecycleImportedFiles;
            PasteCodeBlockSetting.IsOn = preferences.PasteCodeBlock;
            CheckedTasksToBottomSetting.IsOn = preferences.CheckedTasksToBottom;
            PictureExport export = preferences.PictureExport;
            Select(PictureBackgroundSetting, export.Background.ToString());
            Select(PictureMarginsSetting, export.Margins.ToString());
            Select(PictureShapeSetting, export.Shape.ToString());
            PictureFooterSetting.IsOn = export.Footer;
            HotkeyEnabledSetting.IsOn = preferences.HotkeyEnabled;
            NewNoteHotkeySetting.IsOn = preferences.NewNoteHotkeyEnabled;
            ClipboardNoteHotkeySetting.IsOn = preferences.ClipboardNoteHotkeyEnabled;
            SearchHotkeySetting.IsOn = preferences.SearchHotkeyEnabled;
            ChangeSideHotkeySetting.IsOn = preferences.ChangeSideHotkeyEnabled;
            KeepOpenHotkeySetting.IsOn = preferences.KeepOpenHotkeyEnabled;
            ShowShortcut(preferences);
            ShowLogin(_context.LoginState());
            ShowPreview(preferences);
        }
        finally
        {
            _showing = false;
        }
    }

    /// <summary>
    /// Appearance's note, drawn as the stored settings draw a note: the colour a new note takes (blue when it takes none or any,
    /// so the colour style can be seen), its style, font and size. The spacing and the colour chips reach its reader by themselves.
    /// </summary>
    private void ShowPreview(WorkspacePreferences preferences)
    {
        NotePreviewText.IsPreview = true;

        // A bold line, a plain one, and a colour as it is written in a note, so the chips setting shows.
        NotePreviewText.Source = "**Weekly sync**\nThis is how your notes look.\nBrand red #E81123";

        var body = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["FontFamilyBody"];
        string font = preferences.NoteFont;
        NotePreview.FontFamily = font.Length == 0 ? body : new Microsoft.UI.Xaml.Media.FontFamily($"{font}, {body.Source}");
        NotePreview.FontSize = preferences.NoteSize;

        string color = NotePalette.StateOf(preferences.NewNoteColor);
        _ = NotePreview.ApplyTemplate();
        _ = VisualStateManager.GoToState(NotePreview, color == NotePalette.StateOf(null) ? "Note3" : color, useTransitions: false);
        _ = VisualStateManager.GoToState(NotePreview, NotePalette.StateOf(preferences.NoteColorStyle), useTransitions: false);
    }

    // As the tray shows it (LoginStartupRow): on, off, or turned off in Windows, where Noto may not turn it back on.
    private void ShowLogin(LoginStartupState? state)
    {
        bool wasShowing = _showing;
        _showing = true;

        try
        {
            LoginStartupRow row = LoginStartupRow.For(state ?? LoginStartupState.Off);

            LaunchAtLoginSetting.IsOn = row.Checked;
            LaunchAtLoginSetting.IsEnabled = state is not null && row.Enabled;
            LaunchAtLoginNote.Text = state is null
                ? "Not available for this copy of Noto."
                : "Turned off in Windows Startup apps. Turn it back on there.";
            LaunchAtLoginNote.Visibility = state is null || row.TurnedOffInWindows ? Visibility.Visible : Visibility.Collapsed;
            OpenStartupAppsButton.Visibility = row.TurnedOffInWindows ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _showing = wasShowing;
        }
    }

    private static void Select(Selector choice, string tag) =>
        choice.SelectedItem = choice.Items.OfType<SelectorItem>().FirstOrDefault(i => (string)i.Tag == tag);

    private static TEnum Selected<TEnum>(Selector choice)
        where TEnum : struct, Enum =>
        Enum.Parse<TEnum>((string)((SelectorItem)choice.SelectedItem).Tag);

    /// <summary>Writes one change; a refused or failed write is reported and the stored value shown again.</summary>
    private void Write(Func<WorkspacePreferences, bool> write)
    {
        if (_showing || _context is null)
        {
            return;
        }

        bool kept = write(_context.Preferences);
        ShowNotice(kept ? null : NotSaved);

        if (!kept)
        {
            ShowStored();
            return;
        }

        ShowPreview(_context.Preferences);
    }

    private void ShowNotice(string? notice)
    {
        SettingsNoticeText.Text = notice ?? string.Empty;
        SettingsNoticeText.Visibility = notice is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnSideChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => SideSetting.SelectedItem is not null && p.SetEdge(Selected<WorkspaceEdge>(SideSetting)));

    private void OnEscapeChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => EscapeSetting.SelectedItem is not null && p.SetEscape(Selected<EscapeBehavior>(EscapeSetting)));

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => ThemeSetting.SelectedItem is not null && p.SetTheme(Selected<WorkspaceTheme>(ThemeSetting)));

    private void OnNewNoteModeChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => NewNoteModeSetting.SelectedItem is not null && p.SetNewNoteMode(Selected<NoteMode>(NewNoteModeSetting)));

    private void OnAskFolderToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetAskFolder(AskFolderSetting.IsOn));

    private void OnNoteColorStyleChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => NoteColorStyleSetting.SelectedItem is not null && p.SetNoteColorStyle(Selected<NoteColorStyle>(NoteColorStyleSetting)));

    // None's empty tag can come back from XAML as no tag at all, as Default's does below: either way it writes no colour (#245).
    private void OnNewNoteColorChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => NewNoteColorSetting.SelectedItem is ComboBoxItem item && p.SetNewNoteColor(item.Tag as string));

    private void OnColorChipsToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetColorChips(ColorChipsSetting.IsOn));

    private void OnNoteFontChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => NoteFontSetting.SelectedItem is ComboBoxItem item && p.SetNoteFont(FontOf(item)));

    /// <summary>
    /// An item's family: its tag, or the design system's own (stored as empty) for Default, whose empty tag XAML may
    /// hand back as no tag at all (measured: Default could be neither shown nor chosen).
    /// </summary>
    private static string FontOf(ComboBoxItem item) => item.Tag as string ?? NoteText.DefaultFont;

    private void OnNoteSizeChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => NoteSizeSetting.SelectedItem is ComboBoxItem { Tag: string size } && p.SetNoteSize(double.Parse(size, CultureInfo.InvariantCulture)));

    private void OnLineHeightChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => LineHeightSetting.SelectedItem is not null && p.SetLineHeight(Selected<TextSpacing>(LineHeightSetting)));

    private void OnParagraphSpacingChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => ParagraphSpacingSetting.SelectedItem is not null && p.SetParagraphSpacing(Selected<TextSpacing>(ParagraphSpacingSetting)));

    /// <summary>The stored values shown again: a size changed by its shortcut while Settings is open (F13).</summary>
    internal void Refresh() => ShowStored();

    private void OnFormatToolbarChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => FormatToolbarSetting.SelectedItem is not null && p.SetFormatToolbar(Selected<FormatToolbarPlacement>(FormatToolbarSetting)));

    private void OnFileLinksChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => FileLinksSetting.SelectedItem is not null && p.SetFileLinks(Selected<FileLinkStyle>(FileLinksSetting)));

    private void OnColorCopyFormatChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => ColorCopyFormatSetting.SelectedItem is not null && p.SetColorCopyFormat(Selected<ColorCopyFormat>(ColorCopyFormatSetting)));

    private void OnPictureDropChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => PictureDropSetting.SelectedItem is not null && p.SetPictureDrop(Selected<PictureDrop>(PictureDropSetting)));

    private void OnTextFileDropChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => TextFileDropSetting.SelectedItem is not null && p.SetTextFileDrop(Selected<TextFileDrop>(TextFileDropSetting)));

    // #267: the files a drop imports go to Windows' Recycle Bin; read by the drop at once (App.OnSettingChanged).
    private void OnRecycleImportedFilesToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetRecycleImportedFiles(RecycleImportedFilesSetting.IsOn));

    private void OnPasteCodeBlockToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetPasteCodeBlock(PasteCodeBlockSetting.IsOn));

    private void OnCheckedTasksToBottomToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetCheckedTasksToBottom(CheckedTasksToBottomSetting.IsOn));

    // Export pictures (#254): each applies to the next picture.
    private void OnPictureBackgroundChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => PictureBackgroundSetting.SelectedItem is not null && p.SetPictureBackground(Selected<PictureBackground>(PictureBackgroundSetting)));

    private void OnPictureMarginsChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => PictureMarginsSetting.SelectedItem is not null && p.SetPictureMargins(Selected<PictureMargins>(PictureMarginsSetting)));

    private void OnPictureShapeChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => PictureShapeSetting.SelectedItem is not null && p.SetPictureShape(Selected<PictureShape>(PictureShapeSetting)));

    private void OnPictureFooterToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetPictureFooter(PictureFooterSetting.IsOn));

    // How often (#199) is off while automatic backup is, as a shortcut's recorder is while its shortcut is.
    private void OnAutomaticBackupToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetAutomaticBackups(AutomaticBackupSetting.IsOn));

        if (_context is not null)
        {
            BackupFrequencySetting.IsEnabled = _context.Preferences.AutomaticBackups;
        }
    }

    private void OnBackupFrequencyChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => BackupFrequencySetting.SelectedItem is not null && p.SetBackupFrequency(Selected<BackupFrequency>(BackupFrequencySetting)));

    // #233: the folder's path, or the default in words; Use the default only while a folder is chosen.
    private void ShowBackupFolder(string folder)
    {
        bool chosen = folder.Length > 0;
        BackupFolderText.Text = chosen ? folder : "In Noto's data folder";
        DefaultBackupFolderButton.Visibility = chosen ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(BackupFolderButton, $"Change the backup folder, {BackupFolderText.Text}");
    }

    // A folder inside the data folder is refused (what is there is Noto's own); its own backups folder is the default.
    private async void OnBackupFolderClick(object sender, RoutedEventArgs e)
    {
        if (_context is null || await _context.Portability.PickFolder() is not { } picked)
        {
            return;
        }

        if (_context.Portability.BackupFolderFor(picked) is not { } folder)
        {
            ShowNotice("Automatic backups can't go inside Noto's data folder. Choose a folder outside it.");
            return;
        }

        Write(p => p.SetBackupFolder(folder));
        ShowBackupFolder(_context.Preferences.BackupFolder);
    }

    // Use the default collapses once used, so focus moves to Change… rather than being lost.
    private void OnDefaultBackupFolderClick(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetBackupFolder(AutomaticBackups.DefaultFolder));

        if (_context is not null)
        {
            ShowBackupFolder(_context.Preferences.BackupFolder);
            _ = BackupFolderButton.Focus(FocusState.Programmatic);
        }
    }

    private void OnHideOnDeactivationToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetHideOnDeactivation(HideOnDeactivationSetting.IsOn));

    private void OnCtrlEnterHidesToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetCtrlEnterHides(CtrlEnterHidesSetting.IsOn));

    private void OnSingleClickToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetSingleClickOpen(SingleClickSetting.IsOn));

    private void OnHotSideToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetHotSide(HotSideSetting.IsOn));

    private void OnDragRevealToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetDragReveal(DragRevealSetting.IsOn));

    private void OnOpenBarChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => OpenBarSetting.SelectedItem is not null && p.SetOpenBar(Selected<OpenBarMode>(OpenBarSetting)));

    private void OnOpenBarDropToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetOpenBarDrop(OpenBarDropSetting.IsOn));

    private void OnNotificationIconToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetNotificationIcon(NotificationIconSetting.IsOn));

    private void OnOpenLastFolderToggled(object sender, RoutedEventArgs e) =>
        Write(p => p.SetOpenLastFolder(OpenLastFolderSetting.IsOn));

    private void OnNewNotePlacementChanged(object sender, SelectionChangedEventArgs e) =>
        Write(p => NewNotePlacementSetting.SelectedItem is not null && p.SetNewNotePlacement(Selected<NewNotePlacement>(NewNotePlacementSetting)));

    private void OnHotkeyEnabledToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetHotkeyEnabled(HotkeyEnabledSetting.IsOn));

        if (_context is not null)
        {
            ShowShortcut(_context.Preferences);
        }
    }

    private void OnNewNoteHotkeyToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetNewNoteHotkeyEnabled(NewNoteHotkeySetting.IsOn));

        if (_context is not null)
        {
            ShowShortcut(_context.Preferences);
        }
    }

    private void OnClipboardNoteHotkeyToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetClipboardNoteHotkeyEnabled(ClipboardNoteHotkeySetting.IsOn));

        if (_context is not null)
        {
            ShowShortcut(_context.Preferences);
        }
    }

    private void OnSearchHotkeyToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetSearchHotkeyEnabled(SearchHotkeySetting.IsOn));

        if (_context is not null)
        {
            ShowShortcut(_context.Preferences);
        }
    }

    private void OnChangeSideHotkeyToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetChangeSideHotkeyEnabled(ChangeSideHotkeySetting.IsOn));

        if (_context is not null)
        {
            ShowShortcut(_context.Preferences);
        }
    }

    private void OnKeepOpenHotkeyToggled(object sender, RoutedEventArgs e)
    {
        Write(p => p.SetKeepOpenHotkeyEnabled(KeepOpenHotkeySetting.IsOn));

        if (_context is not null)
        {
            ShowShortcut(_context.Preferences);
        }
    }

    // Each stored chord, on its description line and in its recorder's text and name; a recorder only while its
    // shortcut is on, since an off shortcut has nothing to rebind.
    private void ShowShortcut(WorkspacePreferences preferences)
    {
        string shown = HotkeyChord.TryParse(preferences.HotkeyBinding, out HotkeyChord chord) ? HotkeyRebinding.Show(chord) : preferences.HotkeyBinding;

        HotkeyChordText.Text = shown;
        HotkeyRecorder.Content = $"{shown}   Change";
        HotkeyRecorder.IsEnabled = preferences.HotkeyEnabled;
        AutomationProperties.SetName(HotkeyRecorder, $"Show and hide shortcut, {shown}. Select to change it.");

        string note = HotkeyChord.TryParse(preferences.NewNoteHotkeyBinding, out HotkeyChord noteChord) ? HotkeyRebinding.Show(noteChord) : preferences.NewNoteHotkeyBinding;

        NewNoteHotkeyChordText.Text = note;
        NewNoteHotkeyRecorder.Content = $"{note}   Change";
        NewNoteHotkeyRecorder.IsEnabled = preferences.NewNoteHotkeyEnabled;
        AutomationProperties.SetName(NewNoteHotkeyRecorder, $"New note shortcut, {note}. Select to change it.");

        string clip = HotkeyChord.TryParse(preferences.ClipboardNoteHotkeyBinding, out HotkeyChord clipChord) ? HotkeyRebinding.Show(clipChord) : preferences.ClipboardNoteHotkeyBinding;

        ClipboardNoteHotkeyChordText.Text = clip;
        ClipboardNoteHotkeyRecorder.Content = $"{clip}   Change";
        ClipboardNoteHotkeyRecorder.IsEnabled = preferences.ClipboardNoteHotkeyEnabled;
        AutomationProperties.SetName(ClipboardNoteHotkeyRecorder, $"New note from clipboard shortcut, {clip}. Select to change it.");

        string find = HotkeyChord.TryParse(preferences.SearchHotkeyBinding, out HotkeyChord findChord) ? HotkeyRebinding.Show(findChord) : preferences.SearchHotkeyBinding;

        SearchHotkeyChordText.Text = find;
        SearchHotkeyRecorder.Content = $"{find}   Change";
        SearchHotkeyRecorder.IsEnabled = preferences.SearchHotkeyEnabled;
        AutomationProperties.SetName(SearchHotkeyRecorder, $"Search shortcut, {find}. Select to change it.");

        string side = HotkeyChord.TryParse(preferences.ChangeSideHotkeyBinding, out HotkeyChord sideChord) ? HotkeyRebinding.Show(sideChord) : preferences.ChangeSideHotkeyBinding;

        ChangeSideHotkeyChordText.Text = side;
        ChangeSideHotkeyRecorder.Content = $"{side}   Change";
        ChangeSideHotkeyRecorder.IsEnabled = preferences.ChangeSideHotkeyEnabled;
        AutomationProperties.SetName(ChangeSideHotkeyRecorder, $"Change side shortcut, {side}. Select to change it.");

        string keep = HotkeyChord.TryParse(preferences.KeepOpenHotkeyBinding, out HotkeyChord keepChord) ? HotkeyRebinding.Show(keepChord) : preferences.KeepOpenHotkeyBinding;

        KeepOpenHotkeyChordText.Text = keep;
        KeepOpenHotkeyRecorder.Content = $"{keep}   Change";
        KeepOpenHotkeyRecorder.IsEnabled = preferences.KeepOpenHotkeyEnabled;
        AutomationProperties.SetName(KeepOpenHotkeyRecorder, $"Keep Noto open shortcut, {keep}. Select to change it.");
    }

    /// <summary>Whether a recorder is listening: it owns the keyboard, Ctrl+Enter included (#255).</summary>
    internal bool IsRecording => _recording;

    /// <summary>The caption the page draws, which the window drags by.</summary>
    internal UIElement Caption => SettingsCaption;

    /// <summary>The page's own surface colour in the theme it is in now: the Settings window's caption is drawn in it (WindowChrome).</summary>
    internal global::Windows.UI.Color? SurfaceColor => (SettingsLayout.Background as Microsoft.UI.Xaml.Media.SolidColorBrush)?.Color;

    /// <summary>Stops the recorder if it is listening, as if Escape were pressed: the window lost activation, or Settings closed.</summary>
    internal void CancelRecording()
    {
        if (_recording)
        {
            EndRecording("Cancelled. The shortcut is unchanged.");
        }
    }

    private void OnRecorderClick(object sender, RoutedEventArgs e)
    {
        GlobalAction action = ReferenceEquals(sender, NewNoteHotkeyRecorder) ? GlobalAction.NewNote
            : ReferenceEquals(sender, ClipboardNoteHotkeyRecorder) ? GlobalAction.NoteFromClipboard
            : ReferenceEquals(sender, SearchHotkeyRecorder) ? GlobalAction.Search
            : ReferenceEquals(sender, ChangeSideHotkeyRecorder) ? GlobalAction.ChangeSide
            : ReferenceEquals(sender, KeepOpenHotkeyRecorder) ? GlobalAction.KeepOpen
            : GlobalAction.ShowHide;
        if (_recording || _context is null || !_context.Preferences.HotkeyEnabledFor(action))
        {
            return;
        }

        _recordingAction = action;
        _recording = true;
        _context.SuspendHotkey(true);
        RecorderOf(action).Content = "Press the new shortcut…";
        ShowRecorderStatus("Recording. Press the new shortcut, or Escape to cancel.");

        // A chord another application holds is delivered to it and never reaches this page (measured), so it could not
        // be tried and refused. While listening, such a chord is observed below every application's shortcuts, for this
        // recording only, and queued here; every other key reaches this page and is read as it always was.
        _recorderKeys = _context.ObserveRecorderKeys(action, (key, held) => _ = DispatcherQueue.TryEnqueueGuarded(() => Record(key, held)));
    }

    /// <summary>While recording, every key is the recorder's: nothing else in Noto acts on it.</summary>
    private void OnRecorderKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_recording || _context is null)
        {
            return;
        }

        e.Handled = true;
        Record((int)e.Key, Held());
    }

    /// <summary>One key press while recording: a modifier, a key that cannot be used, Escape, or a chord to try.</summary>
    private void Record(int key, HotkeyModifiers held)
    {
        if (!_recording || _context is null)
        {
            return;
        }

        if (key == (int)global::Windows.System.VirtualKey.Escape && held == HotkeyModifiers.None)
        {
            EndRecording("Cancelled. The shortcut is unchanged.");
            return;
        }

        (RecordedKind kind, HotkeyChord chord) = HotkeyRecording.Read(key, held);

        switch (kind)
        {
            case RecordedKind.Modifier:
                RecorderOf(_recordingAction).Content = HotkeyRecording.Partial(held);
                break;

            case RecordedKind.Unsupported:
                ShowRecorderStatus("That key cannot be part of a shortcut. Use a letter, a digit, F1 to F24 or Space, or Escape to cancel.");
                break;

            case RecordedKind.NeedsModifier:
                ShowRecorderStatus("A shortcut needs Ctrl, Alt or Win as well. Try again, or Escape to cancel.");
                break;

            case RecordedKind.Chord:
                // Tried in the safe order; refused (another application holds it), the old chord stays and is announced.
                // Recording ends whatever happens, so the observation never outlives an exception.
                string message = "Cancelled. The shortcut is unchanged.";

                try
                {
                    (HotkeyRebindOutcome _, message) = _context.RebindHotkey(_recordingAction, chord);
                }
                finally
                {
                    EndRecording(message);
                }

                break;
        }
    }

    // Leaving the recorder by any route (Tab, a click elsewhere) cancels: the old chord is never left suspended.
    private void OnRecorderLostFocus(object sender, RoutedEventArgs e) => CancelRecording();

    // Noto's own shortcuts (Ctrl+W, Ctrl+,) are chords the user may be recording: while listening, none of them acts.
    private void OnRecorderAccelerators(UIElement sender, ProcessKeyboardAcceleratorEventArgs args)
    {
        if (_recording)
        {
            args.Handled = true;
        }
    }

    /// <summary>Stops listening, gives the chord back to its owner, and shows what is stored and what happened.</summary>
    private void EndRecording(string message)
    {
        _recording = false;

        try
        {
            if (_context is not null)
            {
                ShowShortcut(_context.Preferences);
            }

            ShowRecorderStatus(message);
        }
        finally
        {
            // The observation ends with the recording, by every route, before the chord is given back.
            IDisposable? keys = _recorderKeys;
            _recorderKeys = null;

            try
            {
                keys?.Dispose();
            }
            finally
            {
                _context?.SuspendHotkey(false);
            }
        }
    }

    private void ShowRecorderStatus(string message)
    {
        TextBlock status = RecorderStatusOf(_recordingAction);
        status.Text = message;
        status.Visibility = Visibility.Visible;
    }

    private static HotkeyModifiers Held()
    {
        static bool Down(global::Windows.System.VirtualKey key) =>
            InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(global::Windows.UI.Core.CoreVirtualKeyStates.Down);

        HotkeyModifiers held = HotkeyModifiers.None;

        if (Down(global::Windows.System.VirtualKey.Control))
        {
            held |= HotkeyModifiers.Ctrl;
        }

        if (Down(global::Windows.System.VirtualKey.Menu))
        {
            held |= HotkeyModifiers.Alt;
        }

        if (Down(global::Windows.System.VirtualKey.Shift))
        {
            held |= HotkeyModifiers.Shift;
        }

        if (Down(global::Windows.System.VirtualKey.LeftWindows) || Down(global::Windows.System.VirtualKey.RightWindows))
        {
            held |= HotkeyModifiers.Win;
        }

        return held;
    }

    private void OnLaunchAtLoginToggled(object sender, RoutedEventArgs e)
    {
        if (_showing || _context is null)
        {
            return;
        }

        // Whatever Windows has afterwards is what is shown, even if it is not what was asked for.
        bool requested = LaunchAtLoginSetting.IsOn;
        LoginStartupState? after = _context.SetLogin(requested);
        ShowLogin(after);
        ShowNotice(after is not null && (after == LoginStartupState.On) == requested ? null : NotSaved);
    }

    private void OnRevealDataFolderClick(object sender, RoutedEventArgs e) =>
        ShowNotice(_context is null || _context.OpenDataFolder() ? null : "The data folder could not be opened.");

    private void OnOpenStartupAppsClick(object sender, RoutedEventArgs e) =>
        ShowNotice(_context is null || _context.OpenStartupApps() ? null : "Windows Settings could not be opened.");

    private void OnShowWelcomeClick(object sender, RoutedEventArgs e) => WelcomeRequested?.Invoke(this, EventArgs.Empty);
}
