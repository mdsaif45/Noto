using Noto.Core.Activation;
using Noto.Core.Editing;
using Noto.Core.Folders;
using Noto.Core.Notes;
using Noto.Core.Settings;
using Noto.Core.Storage;
using Noto.Core.Workspace;
using Noto.UseCases.Workspace;
using Xunit;

namespace Noto.UseCases.Tests.Workspace;

/// <summary>
/// The docked workspace's edge and width resolution (#16 slice 3), and the
/// typed reads and writes behind the settings surface (Slice 1).
/// </summary>
/// <remarks>
/// Against an in-memory <see cref="ISettingsStore"/> that honours the store's
/// contract — a value is "present" only when it has the key's type and passes
/// its rule — so the resolution order is tested without SQLite. The SQLite
/// behaviour of the same keys is covered in Noto.Infrastructure.Tests.
/// </remarks>
public sealed class WorkspacePreferencesTests
{
    private const string Here = @"\\?\DISPLAY#HERE#{e6f07b5f}";

    public enum Stored
    {
        Absent,
        Valid,
        Invalid,
        Corrupt,
    }

    // ------------------------------------------------------------ edge

    [Theory]
    [InlineData(WorkspaceEdge.Left)]
    [InlineData(WorkspaceEdge.Right)]
    public void The_edge_is_the_stored_one(WorkspaceEdge edge)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceEdge.Name, edge);

        Assert.Equal(edge, new WorkspacePreferences(store).Edge);
    }

    [Fact]
    public void With_no_stored_edge_it_is_right()
    {
        Assert.Equal(WorkspaceEdge.Right, new WorkspacePreferences(new FakeSettings()).Edge);
    }

    // ------------------------------------- Escape and deactivation (slice 6)

    [Theory]
    [InlineData(EscapeBehavior.LeaveFolderOrHide)]
    [InlineData(EscapeBehavior.LeaveFolder)]
    [InlineData(EscapeBehavior.Hide)]
    [InlineData(EscapeBehavior.None)]
    public void The_escape_behaviour_is_the_stored_one(EscapeBehavior behaviour)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceEscape.Name, behaviour);

        Assert.Equal(behaviour, new WorkspacePreferences(store).Escape);
    }

    [Fact]
    public void With_no_stored_escape_behaviour_it_is_leave_folder_or_hide()
    {
        // SideNotes' own default (feature inventory A12, CONFIRMED).
        Assert.Equal(EscapeBehavior.LeaveFolderOrHide, new WorkspacePreferences(new FakeSettings()).Escape);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hiding_on_deactivation_is_the_stored_choice(bool hide)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceHideOnDeactivation.Name, hide);

        Assert.Equal(hide, new WorkspacePreferences(store).HideOnDeactivation);
    }

    [Fact]
    public void With_nothing_stored_noto_is_not_docked()
    {
        // #203: Dock is opt-in; the floating, snapped window is what Noto is.
        Assert.False(new WorkspacePreferences(new FakeSettings()).Dock);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dock_is_the_stored_choice(bool dock)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceDock.Name, dock);

        Assert.Equal(dock, new WorkspacePreferences(store).Dock);
    }

    [Fact]
    public void With_nothing_stored_the_workspace_hides_on_deactivation()
    {
        // The slice 6 design gate: on by default.
        Assert.True(new WorkspacePreferences(new FakeSettings()).HideOnDeactivation);
    }

    [Fact]
    public void With_nothing_stored_neither_edge_reveal_is_on()
    {
        // #185: no surprise reveals; each is turned on by the user, independently (principle 7).
        var preferences = new WorkspacePreferences(new FakeSettings());

        Assert.False(preferences.HotSide);
        Assert.False(preferences.DragReveal);
    }

    [Fact]
    public void With_nothing_stored_the_open_bar_is_off_and_takes_drops_once_on()
    {
        // #185 part 2: no handle on the user's screen until asked for (principle 7); a drop aimed at it is no surprise.
        var preferences = new WorkspacePreferences(new FakeSettings());

        Assert.Equal(OpenBarMode.Off, preferences.OpenBar);
        Assert.True(preferences.OpenBarDrop);
    }

    [Fact]
    public void With_nothing_stored_the_tray_icon_is_shown()
    {
        // TR1: the icon is there from the first launch (it is the visible handle); the user turns it off (principle 7).
        Assert.True(new WorkspacePreferences(new FakeSettings()).NotificationIcon);
    }

    [Fact]
    public void With_nothing_stored_Ctrl_Enter_does_not_hide()
    {
        // #255: Ctrl+Enter keeps today's meaning until the user turns hiding on.
        Assert.False(new WorkspacePreferences(new FakeSettings()).CtrlEnterHides);
    }

    // ------------------------------------------------ width resolution

    public static TheoryData<Stored, Stored, double> Chain()
    {
        // own = 500 when valid, global = 700 when valid.
        var data = new TheoryData<Stored, Stored, double>();

        foreach (Stored own in Enum.GetValues<Stored>())
        {
            foreach (Stored global in Enum.GetValues<Stored>())
            {
                double expected = own == Stored.Valid ? 500 : global == Stored.Valid ? 700 : 360;
                data.Add(own, global, expected);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Chain))]
    public void Width_resolves_own_then_global_then_360(Stored own, Stored global, double expected)
    {
        var store = new FakeSettings();
        Plant(store, SettingKeys.WorkspaceWidthByScope.For(Here).Name, own, 500);
        Plant(store, SettingKeys.WorkspaceWidth.Name, global, 700);

        Assert.Equal(expected, new WorkspacePreferences(store).WidthFor(Here));

        // Resolving never writes: a width that did not fit, or fell back, is
        // left exactly as stored.
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void Another_displays_width_is_not_this_ones()
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceWidthByScope.For("elsewhere").Name, 800.0);

        Assert.Equal(360, new WorkspacePreferences(store).WidthFor(Here));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(5000)]
    public void An_out_of_geometry_width_is_returned_unclamped(double stored)
    {
        // Fitting it to a display is the platform's job, against that
        // display's live work area. Here it is what the user chose.
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceWidthByScope.For(Here).Name, stored);

        Assert.Equal(stored, new WorkspacePreferences(store).WidthFor(Here));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_blank_scope_is_rejected(string scope)
    {
        var preferences = new WorkspacePreferences(new FakeSettings());

        Assert.Throws<ArgumentException>(() => preferences.WidthFor(scope));
        Assert.Throws<ArgumentException>(() => preferences.RememberWidth(scope, 400));
    }

    // -------------------------------------------------- remembering

    [Fact]
    public void Remembering_writes_this_displays_width_then_the_global_one()
    {
        var store = new FakeSettings();

        Assert.True(new WorkspacePreferences(store).RememberWidth(Here, 512.5));

        Assert.Equal(
            [SettingKeys.WorkspaceWidthByScope.For(Here).Name, SettingKeys.WorkspaceWidth.Name],
            store.Writes);
        Assert.Equal(512.5, store.Raw(SettingKeys.WorkspaceWidthByScope.For(Here).Name));
        Assert.Equal(512.5, store.Raw(SettingKeys.WorkspaceWidth.Name));
    }

    [Fact]
    public void A_remembered_width_is_what_this_display_opens_with_next()
    {
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);

        Assert.True(preferences.RememberWidth(Here, 612));

        Assert.Equal(612, preferences.WidthFor(Here));
        Assert.Equal(612, preferences.WidthFor("a-display-with-none-of-its-own"));
    }

    [Fact]
    public void Remembering_does_not_touch_other_displays()
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceWidthByScope.For("elsewhere").Name, 800.0);

        Assert.True(new WorkspacePreferences(store).RememberWidth(Here, 400));

        Assert.Equal(800.0, store.Raw(SettingKeys.WorkspaceWidthByScope.For("elsewhere").Name));
    }

    [Fact]
    public void A_storage_failure_is_reported_not_thrown_and_the_other_key_is_still_written()
    {
        var store = new FakeSettings { FailWritesTo = SettingKeys.WorkspaceWidthByScope.For(Here).Name };

        bool saved = new WorkspacePreferences(store).RememberWidth(Here, 400);

        Assert.False(saved);
        Assert.Equal(400.0, store.Raw(SettingKeys.WorkspaceWidth.Name));
    }

    [Fact]
    public void A_failed_global_write_still_leaves_this_displays_width()
    {
        var store = new FakeSettings { FailWritesTo = SettingKeys.WorkspaceWidth.Name };

        bool saved = new WorkspacePreferences(store).RememberWidth(Here, 400);

        Assert.False(saved);
        Assert.Equal(400.0, store.Raw(SettingKeys.WorkspaceWidthByScope.For(Here).Name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void An_invalid_width_is_not_remembered(double width)
    {
        var store = new FakeSettings();

        Assert.False(new WorkspacePreferences(store).RememberWidth(Here, width));
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void A_null_store_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new WorkspacePreferences(null!));
    }

    private static void Plant(FakeSettings store, string name, Stored state, double value)
    {
        switch (state)
        {
            case Stored.Valid:
                store.Seed(name, value);
                break;
            case Stored.Invalid:
                store.Seed(name, -1.0);
                break;
            case Stored.Corrupt:
                store.Seed(name, "not a number");
                break;
            default:
                break;
        }
    }

    // ------------------------------------- the settings surface (Slice 1)

    [Fact]
    public void With_nothing_stored_the_settings_surface_shows_the_documented_defaults()
    {
        var preferences = new WorkspacePreferences(new FakeSettings());

        Assert.Equal(WorkspaceTheme.System, preferences.Theme);
        Assert.Equal(NoteColorStyle.Fill, preferences.NoteColorStyle);
        Assert.Equal(TextSpacing.Normal, preferences.LineHeight);
        Assert.Equal(TextSpacing.Normal, preferences.ParagraphSpacing);
        Assert.True(preferences.SingleClickOpen);
        Assert.False(preferences.OpenLastFolder);
        Assert.Empty(preferences.RecentOpenedFolders);
        Assert.True(preferences.HideOnDeactivation);
        Assert.False(preferences.Dock);
        Assert.True(preferences.HotkeyEnabled);
        Assert.Equal("Ctrl+Alt+Win+Space", preferences.HotkeyBinding);
        Assert.Equal(WorkspaceEdge.Right, preferences.Edge);
        Assert.Equal(EscapeBehavior.LeaveFolderOrHide, preferences.Escape);
        Assert.Equal(NoteMode.Markdown, preferences.NewNoteMode);
        Assert.Equal(string.Empty, preferences.BackupFolder);
        Assert.False(preferences.RecycleImportedFiles);
        Assert.False(preferences.AskFolder);
        Assert.Equal("random", preferences.NewNoteColor);
        Assert.True(preferences.ColorChips);
        Assert.Equal(ColorCopyFormat.AsWritten, preferences.ColorCopyFormat);
    }

    [Theory]
    [InlineData(GlobalAction.ShowHide, "activation.hotkey", true, "Ctrl+Alt+Win+Space")]
    [InlineData(GlobalAction.NewNote, "activation.new-note", false, "Ctrl+Shift+Win+N")]
    [InlineData(GlobalAction.NoteFromClipboard, "activation.clipboard-note", false, "Ctrl+Shift+Win+V")]
    [InlineData(GlobalAction.Search, "activation.search", false, "Ctrl+Shift+Win+F")]
    [InlineData(GlobalAction.ChangeSide, "activation.change-side", false, "Ctrl+Shift+Win+S")]
    [InlineData(GlobalAction.KeepOpen, "activation.keep-open", false, "Ctrl+Shift+Win+K")]
    public void Each_global_shortcut_reads_and_writes_its_own_keys(GlobalAction action, string prefix, bool on, string chord)
    {
        // #198: every action has its own pair of keys, so none falls through to show/hide's.
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);

        Assert.Equal(on, preferences.HotkeyEnabledFor(action));
        Assert.Equal(chord, preferences.HotkeyBindingFor(action));

        Assert.True(preferences.SetHotkeyBindingFor(action, HotkeyChord.Parse("Ctrl+Alt+Win+F12")));
        Assert.Equal([$"{prefix}.binding"], store.Writes);
        Assert.Equal("Ctrl+Alt+Win+F12", preferences.HotkeyBindingFor(action));
    }

    [Fact]
    public void The_change_side_and_keep_open_shortcuts_are_turned_on_through_their_own_keys()
    {
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);

        Assert.True(preferences.SetChangeSideHotkeyEnabled(true));
        Assert.True(preferences.SetKeepOpenHotkeyEnabled(true));

        Assert.Equal(["activation.change-side.enabled", "activation.keep-open.enabled"], store.Writes);
        Assert.True(preferences.HotkeyEnabledFor(GlobalAction.ChangeSide));
        Assert.True(preferences.HotkeyEnabledFor(GlobalAction.KeepOpen));
        Assert.True(preferences.HotkeyEnabled);
        Assert.False(preferences.SearchHotkeyEnabled);
    }

    public static TheoryData<string, string, object> Setters => new()
    {
        { "SetEdge", SettingKeys.WorkspaceEdge.Name, WorkspaceEdge.Left },
        { "SetEscape", SettingKeys.WorkspaceEscape.Name, EscapeBehavior.None },
        { "SetCtrlEnterHides", SettingKeys.WorkspaceCtrlEnterHides.Name, true },
        { "SetHideOnDeactivation", SettingKeys.WorkspaceHideOnDeactivation.Name, false },
        { "SetDock", SettingKeys.WorkspaceDock.Name, true },
        { "SetSingleClickOpen", SettingKeys.WorkspaceSingleClickOpen.Name, false },
        { "SetHotSide", SettingKeys.HotSideEnabled.Name, true },
        { "SetDragReveal", SettingKeys.DragRevealEnabled.Name, true },
        { "SetOpenBar", SettingKeys.OpenBarMode.Name, OpenBarMode.HideWhenIdle },
        { "SetOpenBarDrop", SettingKeys.OpenBarDrop.Name, false },
        { "SetNotificationIcon", SettingKeys.TrayIconEnabled.Name, false },
        { "SetNewNotePlacement", SettingKeys.NotesNewPlacement.Name, NewNotePlacement.AboveSelected },
        { "SetOpenLastFolder", SettingKeys.WorkspaceOpenLastFolder.Name, true },
        { "SetTheme", SettingKeys.AppearanceTheme.Name, WorkspaceTheme.Dark },
        { "SetThemeFile", SettingKeys.AppearanceThemeFile.Name, "Harbour.nototheme" },
        { "SetNoteColorStyle", SettingKeys.AppearanceNoteColorStyle.Name, NoteColorStyle.Bar },
        { "SetLineHeight", SettingKeys.AppearanceLineHeight.Name, TextSpacing.Relaxed },
        { "SetParagraphSpacing", SettingKeys.AppearanceParagraphSpacing.Name, TextSpacing.Compact },
        { "SetNewNoteMode", SettingKeys.NotesNewMode.Name, NoteMode.Code },
        { "SetAskFolder", SettingKeys.NotesAskFolder.Name, true },
        { "SetNewNoteColor", SettingKeys.AppearanceNewNoteColor.Name, "note3" },
        { "SetColorChips", SettingKeys.AppearanceColorChips.Name, false },
        { "SetColorCopyFormat", SettingKeys.EditorColorCopyFormat.Name, ColorCopyFormat.Rgb },
        { "SetFormatToolbar", SettingKeys.EditorFormatToolbarPlacement.Name, FormatToolbarPlacement.Below },
        { "SetHotkeyEnabled", SettingKeys.HotkeyEnabled.Name, false },
        { "SetHotkeyBinding", SettingKeys.HotkeyBinding.Name, "Ctrl+Alt+Win+K" },
        { "SetBackupFolder", SettingKeys.BackupFolder.Name, @"D:\Backups\Noto" },
        { "SetRecycleImportedFiles", SettingKeys.ImportingRecycleFiles.Name, true },
    };

    [Theory]
    [MemberData(nameof(Setters))]
    public void Each_setter_writes_its_own_key_once_announces_it_and_reads_back(string setter, string key, object value)
    {
        var store = new FakeSettings();
        var announced = new List<string>();
        store.SettingChanged += (_, e) => announced.Add(e.Key.Name);
        var preferences = new WorkspacePreferences(store);

        Assert.True(Set(preferences, setter, value));

        // One write, of that key only, announced once: the owner is told exactly what changed.
        Assert.Equal([key], store.Writes);
        Assert.Equal([key], announced);
        Assert.Equal(value, store.Raw(key));
        Assert.Equal(value, Get(new WorkspacePreferences(store), setter));
    }

    [Theory]
    [InlineData("SetEdge", 7)]
    [InlineData("SetEscape", 9)]
    [InlineData("SetTheme", 5)]
    [InlineData("SetNewNotePlacement", 4)]
    [InlineData("SetNoteColorStyle", 3)]
    [InlineData("SetLineHeight", 3)]
    [InlineData("SetParagraphSpacing", 3)]
    [InlineData("SetNewNoteMode", 3)]
    [InlineData("SetOpenBar", 3)]
    [InlineData("SetColorCopyFormat", 4)]
    [InlineData("SetFormatToolbar", 3)]
    public void A_value_that_is_not_a_member_is_refused_and_nothing_is_written(string setter, int undefined)
    {
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);
        object value = setter switch
        {
            "SetEdge" => (WorkspaceEdge)undefined,
            "SetEscape" => (EscapeBehavior)undefined,
            "SetNewNotePlacement" => (NewNotePlacement)undefined,
            "SetNoteColorStyle" => (NoteColorStyle)undefined,
            "SetLineHeight" or "SetParagraphSpacing" => (TextSpacing)undefined,
            "SetNewNoteMode" => (NoteMode)undefined,
            "SetOpenBar" => (OpenBarMode)undefined,
            "SetColorCopyFormat" => (ColorCopyFormat)undefined,
            "SetFormatToolbar" => (FormatToolbarPlacement)undefined,
            _ => (WorkspaceTheme)undefined,
        };

        Assert.False(Set(preferences, setter, value));
        Assert.Empty(store.Writes);
    }

    [Theory]
    [MemberData(nameof(Setters))]
    public void A_storage_failure_is_reported_as_not_kept_and_never_thrown(string setter, string key, object value)
    {
        var store = new FakeSettings { FailWritesTo = key };

        Assert.False(Set(new WorkspacePreferences(store), setter, value));
        Assert.Null(store.Raw(key));
    }

    [Theory]
    [InlineData("Backups")]
    [InlineData(@"D:\Backups\")]
    [InlineData(@"D:\Backups\..\Noto")]
    public void A_backup_folder_not_absolute_and_normal_is_refused_and_a_stored_one_reads_as_the_default(string folder)
    {
        // #233: one folder is stored one way, absolute; a row written otherwise (by hand, say) means the default.
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);

        Assert.False(preferences.SetBackupFolder(folder));
        Assert.Empty(store.Writes);

        store.Seed(SettingKeys.BackupFolder.Name, folder);
        Assert.Equal(string.Empty, preferences.BackupFolder);
    }

    [Theory]
    [InlineData("note7")]
    [InlineData("NOTE1")]
    [InlineData("Blue")]
    public void A_new_note_colour_that_is_not_one_of_the_six_is_refused_and_nothing_is_written(string colorKey)
    {
        // #245: the palette's keys (ADR-011), or none; never a name or a seventh key.
        var store = new FakeSettings();

        Assert.False(new WorkspacePreferences(store).SetNewNoteColor(colorKey));
        Assert.Empty(store.Writes);
    }

    [Fact]
    public void None_is_stored_as_empty_and_read_back_as_none_not_random()
    {
        // #245's stored choice keeps its meaning (#341): empty is None, and only an absent row is Random.
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);
        Assert.True(preferences.SetNewNoteColor("note1"));

        Assert.True(preferences.SetNewNoteColor(null));

        Assert.Equal(string.Empty, store.Raw(SettingKeys.AppearanceNewNoteColor.Name));
        Assert.Equal(string.Empty, new WorkspacePreferences(store).NewNoteColor);
    }

    [Fact]
    public void Random_is_stored_by_name_and_is_what_a_store_with_no_row_reads()
    {
        var store = new FakeSettings();
        Assert.Equal("random", new WorkspacePreferences(store).NewNoteColor);
        Assert.Empty(store.Writes);

        Assert.True(new WorkspacePreferences(store).SetNewNoteColor(NewNoteColour.Random));

        Assert.Equal("random", store.Raw(SettingKeys.AppearanceNewNoteColor.Name));
    }

    [Fact]
    public void A_stored_theme_or_click_setting_of_the_wrong_kind_reads_as_its_default()
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.AppearanceTheme.Name, "Purple");
        store.Seed(SettingKeys.WorkspaceSingleClickOpen.Name, "yes");

        var preferences = new WorkspacePreferences(store);

        Assert.Equal(WorkspaceTheme.System, preferences.Theme);
        Assert.True(preferences.SingleClickOpen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_click_choice_already_stored_is_kept_whatever_the_default_is(bool chosen)
    {
        // #415 made one click the default: a user who had turned it off, or on, before keeps that.
        var store = new FakeSettings();
        store.Seed(SettingKeys.WorkspaceSingleClickOpen.Name, chosen);

        Assert.Equal(chosen, new WorkspacePreferences(store).SingleClickOpen);
        Assert.Empty(store.Writes);
    }

    // ------------------------------------- folder history (#193)

    [Fact]
    public void An_opened_folder_is_remembered_first_once_and_survives_a_new_reader()
    {
        var store = new FakeSettings();
        var preferences = new WorkspacePreferences(store);
        FolderId a = FolderId.New(), b = FolderId.New();

        Assert.True(preferences.RememberOpenedFolder(a, [a, b]));
        Assert.True(preferences.RememberOpenedFolder(b, [a, b]));
        Assert.True(preferences.RememberOpenedFolder(a, [a, b]));

        Assert.Equal([a, b], preferences.RecentOpenedFolders);
        Assert.Equal([a, b], new WorkspacePreferences(store).RecentOpenedFolders);
        Assert.Equal([SettingKeys.WorkspaceRecentFolders.Name], store.Writes.Distinct());
    }

    [Fact]
    public void A_folder_that_no_longer_exists_falls_out_when_the_list_is_next_written()
    {
        var preferences = new WorkspacePreferences(new FakeSettings());
        FolderId gone = FolderId.New(), kept = FolderId.New(), opened = FolderId.New();
        preferences.RememberOpenedFolder(gone, [gone, kept]);
        preferences.RememberOpenedFolder(kept, [gone, kept]);

        Assert.True(preferences.RememberOpenedFolder(opened, [kept, opened]));

        Assert.Equal([opened, kept], preferences.RecentOpenedFolders);
    }

    [Fact]
    public void Opening_folders_never_touches_the_move_list_and_moving_never_touches_the_opened_list()
    {
        var preferences = new WorkspacePreferences(new FakeSettings());
        FolderId opened = FolderId.New(), moved = FolderId.New();

        preferences.RememberOpenedFolder(opened, [opened, moved]);
        Assert.Empty(preferences.RecentMoveFolders);

        preferences.RememberMoveTarget(moved, []);
        Assert.Equal([opened], preferences.RecentOpenedFolders);
    }

    [Fact]
    public void A_storage_failure_recording_an_opened_folder_is_reported_and_never_thrown()
    {
        var preferences = new WorkspacePreferences(new FakeSettings { FailWritesTo = SettingKeys.WorkspaceRecentFolders.Name });
        FolderId folder = FolderId.New();

        Assert.False(preferences.RememberOpenedFolder(folder, [folder]));
        Assert.Empty(preferences.RecentOpenedFolders);
    }

    // ------------------------------------------- formatting toolbar placement (D25, J6)

    [Fact]
    public void With_nothing_stored_the_toolbar_is_above()
    {
        Assert.Equal(FormatToolbarPlacement.Above, new WorkspacePreferences(new FakeSettings()).FormatToolbar);
    }

    [Theory]
    [InlineData(FormatToolbarPlacement.Above)]
    [InlineData(FormatToolbarPlacement.Below)]
    [InlineData(FormatToolbarPlacement.Off)]
    public void The_toolbar_placement_is_the_stored_one(FormatToolbarPlacement placement)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.EditorFormatToolbarPlacement.Name, placement);

        Assert.Equal(placement, new WorkspacePreferences(store).FormatToolbar);
    }

    [Theory]
    [InlineData(false, FormatToolbarPlacement.Off)]
    [InlineData(true, FormatToolbarPlacement.Above)]
    public void An_older_store_holding_the_on_off_key_reads_as_off_or_above(bool legacy, FormatToolbarPlacement expected)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.EditorFormatToolbarLegacy.Name, legacy);

        Assert.Equal(expected, new WorkspacePreferences(store).FormatToolbar);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_stored_placement_wins_over_the_old_on_off_key_so_the_two_never_contradict(bool legacy)
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.EditorFormatToolbarLegacy.Name, legacy);
        var preferences = new WorkspacePreferences(store);

        // The user turned it off before, and now chooses Below: the old False must not bring Off back.
        Assert.True(preferences.SetFormatToolbar(FormatToolbarPlacement.Below));
        Assert.Equal(FormatToolbarPlacement.Below, preferences.FormatToolbar);

        Assert.True(preferences.SetFormatToolbar(FormatToolbarPlacement.Above));
        Assert.Equal(FormatToolbarPlacement.Above, preferences.FormatToolbar);

        // Only the new key is ever written.
        Assert.Equal([SettingKeys.EditorFormatToolbarPlacement.Name, SettingKeys.EditorFormatToolbarPlacement.Name], store.Writes);
    }

    [Fact]
    public void A_stored_value_that_is_not_a_member_reads_as_above_even_after_an_old_off()
    {
        var store = new FakeSettings();
        store.Seed(SettingKeys.EditorFormatToolbarPlacement.Name, (FormatToolbarPlacement)9);

        Assert.Equal(FormatToolbarPlacement.Above, new WorkspacePreferences(store).FormatToolbar);
    }

    private static bool Set(WorkspacePreferences preferences, string setter, object value) => setter switch
    {
        "SetEdge" => preferences.SetEdge((WorkspaceEdge)value),
        "SetEscape" => preferences.SetEscape((EscapeBehavior)value),
        "SetCtrlEnterHides" => preferences.SetCtrlEnterHides((bool)value),
        "SetHideOnDeactivation" => preferences.SetHideOnDeactivation((bool)value),
        "SetDock" => preferences.SetDock((bool)value),
        "SetSingleClickOpen" => preferences.SetSingleClickOpen((bool)value),
        "SetHotSide" => preferences.SetHotSide((bool)value),
        "SetDragReveal" => preferences.SetDragReveal((bool)value),
        "SetOpenBar" => preferences.SetOpenBar((OpenBarMode)value),
        "SetOpenBarDrop" => preferences.SetOpenBarDrop((bool)value),
        "SetNotificationIcon" => preferences.SetNotificationIcon((bool)value),
        "SetNewNotePlacement" => preferences.SetNewNotePlacement((NewNotePlacement)value),
        "SetOpenLastFolder" => preferences.SetOpenLastFolder((bool)value),
        "SetTheme" => preferences.SetTheme((WorkspaceTheme)value),
        "SetThemeFile" => preferences.SetThemeFile((string)value),
        "SetNoteColorStyle" => preferences.SetNoteColorStyle((NoteColorStyle)value),
        "SetLineHeight" => preferences.SetLineHeight((TextSpacing)value),
        "SetParagraphSpacing" => preferences.SetParagraphSpacing((TextSpacing)value),
        "SetNewNoteMode" => preferences.SetNewNoteMode((NoteMode)value),
        "SetAskFolder" => preferences.SetAskFolder((bool)value),
        "SetNewNoteColor" => preferences.SetNewNoteColor((string)value),
        "SetColorChips" => preferences.SetColorChips((bool)value),
        "SetColorCopyFormat" => preferences.SetColorCopyFormat((ColorCopyFormat)value),
        "SetFormatToolbar" => preferences.SetFormatToolbar((FormatToolbarPlacement)value),
        "SetHotkeyEnabled" => preferences.SetHotkeyEnabled((bool)value),
        "SetHotkeyBinding" => preferences.SetHotkeyBinding(HotkeyChord.Parse((string)value)),
        "SetBackupFolder" => preferences.SetBackupFolder((string)value),
        "SetRecycleImportedFiles" => preferences.SetRecycleImportedFiles((bool)value),
        _ => throw new ArgumentOutOfRangeException(nameof(setter), setter, null),
    };

    private static object Get(WorkspacePreferences preferences, string setter) => setter switch
    {
        "SetEdge" => preferences.Edge,
        "SetEscape" => preferences.Escape,
        "SetCtrlEnterHides" => preferences.CtrlEnterHides,
        "SetHideOnDeactivation" => preferences.HideOnDeactivation,
        "SetDock" => preferences.Dock,
        "SetSingleClickOpen" => preferences.SingleClickOpen,
        "SetHotSide" => preferences.HotSide,
        "SetDragReveal" => preferences.DragReveal,
        "SetOpenBar" => preferences.OpenBar,
        "SetOpenBarDrop" => preferences.OpenBarDrop,
        "SetNotificationIcon" => preferences.NotificationIcon,
        "SetNewNotePlacement" => preferences.NewNotePlacement,
        "SetOpenLastFolder" => preferences.OpenLastFolder,
        "SetTheme" => preferences.Theme,
        "SetThemeFile" => preferences.ThemeFile,
        "SetNoteColorStyle" => preferences.NoteColorStyle,
        "SetLineHeight" => preferences.LineHeight,
        "SetParagraphSpacing" => preferences.ParagraphSpacing,
        "SetNewNoteMode" => preferences.NewNoteMode,
        "SetAskFolder" => preferences.AskFolder,
        "SetNewNoteColor" => preferences.NewNoteColor,
        "SetColorChips" => preferences.ColorChips,
        "SetColorCopyFormat" => preferences.ColorCopyFormat,
        "SetFormatToolbar" => preferences.FormatToolbar,
        "SetHotkeyEnabled" => preferences.HotkeyEnabled,
        "SetHotkeyBinding" => preferences.HotkeyBinding,
        "SetBackupFolder" => preferences.BackupFolder,
        "SetRecycleImportedFiles" => preferences.RecycleImportedFiles,
        _ => throw new ArgumentOutOfRangeException(nameof(setter), setter, null),
    };

    [Theory]
    [InlineData(@"..\Harbour.nototheme")]
    [InlineData(@"C:\themes\Harbour.nototheme")]
    [InlineData("sub/Harbour.nototheme")]
    [InlineData("Harbour.json")]
    public void A_theme_file_that_is_not_a_bare_installed_name_is_refused_and_nothing_is_written(string file)
    {
        // #269 (ADR-023 §8): no value can point outside the themes folder.
        var store = new FakeSettings();

        Assert.False(new WorkspacePreferences(store).SetThemeFile(file));
        Assert.Empty(store.Writes);
    }
}
