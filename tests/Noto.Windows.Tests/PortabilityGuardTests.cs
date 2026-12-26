using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Data portability's wiring (ADR-020 §3, §6), held by the build: a restore is applied before anything opens the
/// database and only after the user said so, Cancel being the default; the restart passes on only the data root; the
/// work runs one at a time, off the UI thread, with its result said politely and its failure on the notice line.
/// What it does on a running build is Invoke-Portability.ps1's.
/// </summary>
public sealed class PortabilityGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string App = Code(Path.Join(Windows, "App.xaml.cs"));
    private static readonly string Data = Code(Path.Join(Windows, "SettingsPage.Data.cs"));
    private static readonly string Portability = Code(Path.Join(Windows, "DataPortability.cs"));

    [Fact]
    public void A_restore_is_applied_after_the_claim_and_before_the_database_opens()
    {
        string launch = Body(App, "OnLaunched");
        int claim = Index(launch, "if (!(login ? ClaimForLogin(paths) : ClaimDataRoot(paths, automation)))");
        int apply = Index(launch, "RestoreOutcome restored = PendingRestore.ApplyIfPending(paths, TimeProvider.System);");
        int open = Index(launch, "var database = new NotoDatabase(paths.DatabaseFile, log);");

        Assert.True(claim < apply && apply < open, $"claim {claim}, apply {apply}, open {open}");
        Assert.Equal(1, Regex.Count(App, @"PendingRestore\.ApplyIfPending\("));
        Assert.Contains("main.ShowRestoreOutcome(restored);", launch, StringComparison.Ordinal);

        // A restore that rolled back is said, and said again after the first folder load, which clears the notice line
        // (measured: without it, the notice was gone before the window was seen).
        string main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
        Assert.Matches(@"HideNotice\(\);\s*if \(_restoreNotice is \{ \} restored\)\s*\{\s*_restoreNotice = null;\s*ShowNotice\(restored\);", Body(main, "Refresh"));
        Assert.Contains("_restoreNotice = \"The backup couldn't be restored, so your notes are as they were.\";", Code(Path.Join(Windows, "MainWindow.Portability.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_restart_quits_through_the_one_end_and_passes_on_only_the_data_root()
    {
        // A close that was cancelled leaves no restart for a later close (#399).
        Assert.Matches(@"private bool Restart\(\)\s*\{\s*_restartAfterRelease = true;\s*Quit\(\);\s*if \(!_closing\)\s*\{\s*_restartAfterRelease = false;\s*\}\s*return _closing;\s*\}", App);

        // At the end of ReleaseResources: after the database and the data root's claim are let go.
        string release = Body(App, "ReleaseResources");
        Assert.True(Index(release, "_ownership?.Dispose();") < Index(release, "if (_restartAfterRelease)"));
        Assert.Contains("_ = Relaunch.Start(Environment.GetCommandLineArgs().Where(a => a.StartsWith(DataRootSwitch, StringComparison.Ordinal)));", release, StringComparison.Ordinal);
    }

    [Fact]
    public void A_restore_is_checked_then_confirmed_with_Cancel_the_default_and_the_present_backed_up_first()
    {
        string restore = Data[Index(Data, "private async void OnRestoreClick")..Index(Data, "private async void OnExportClick")];

        Assert.True(Index(restore, "await data.Check(file, progress, cancellation);") < Index(restore, "var confirm = new ContentDialog"));
        Assert.Matches(@"if \(manifest is null\)\s*\{\s*ShowNotice\(DataPortability\.Explain\(problem!\.Value\)\);", restore);
        Assert.Contains("DefaultButton = ContentDialogButton.Close,", restore, StringComparison.Ordinal);
        Assert.Matches(@"if \(await confirm\.ShowAsync\(\) != ContentDialogResult\.Primary\)\s*\{\s*data\.Discard\(\);", restore);

        string restart = Body(Portability, "RestoreAndRestart");
        Assert.Contains("restarting = await BackUpThenRestart(manifest, progress, cancellation);", restart, StringComparison.Ordinal);

        // #399: not restarting leaves no restore for a later start, and the safety backup is taken again until nothing was
        // changed while it was written, the note being edited saved before each look.
        Assert.Matches(@"finally\s*\{\s*if \(!restarting\)\s*\{\s*PendingRestore\.Discard\(paths\);", restart);
        Assert.Matches(@"do\s*\{\s*_ = changes\.SinceLastAsked\(\);\s*_ = await Task\.Run\(\(\) => BackupWriter\.Create\(database, paths\.AttachmentsDirectory, safety,[^;]*;\s*if \(!saveOpenNote\(\)\)\s*\{\s*return false;\s*\}\s*\}\s*while \(changes\.SinceLastAsked\(\)\);\s*(//[^\n]*\n\s*)*changes\.Dispose\(\);\s*PendingRestore\.Commit\(paths, manifest\);\s*return restart\(\);", Body(Portability, "BackUpThenRestart"));
    }

    [Fact]
    public void Work_runs_one_at_a_time_off_the_UI_thread_and_its_failure_changes_nothing_it_says()
    {
        string run = Body(Portability, "Run");
        string claim = Body(Portability, "Claim");
        Assert.Contains("Claim();", run, StringComparison.Ordinal);
        Assert.Contains("if (Interlocked.Exchange(ref _busy, 1) != 0)", claim, StringComparison.Ordinal);
        Assert.Contains("return await Task.Run(work);", run, StringComparison.Ordinal);

        string work = Body(Data, "Work");
        Assert.Contains("SetRowsEnabled(false);", work, StringComparison.Ordinal);
        Assert.Matches(@"catch \(OperationCanceledException\)\s*\{\s*result = ""Cancelled\. Nothing was changed\."";", work);
        Assert.Matches(@"catch \(PortabilityException\)\s*\{\s*ShowNotice\(", work);
        Assert.Matches(@"finally\s*\{\s*_work = null;\s*SetRowsEnabled\(true\);", work);

        // Work that began while a picker was open is said, not thrown (#401): the callers are async void, so an exception they
        // do not catch ends Noto.
        Assert.Contains("throw new PortabilityBusyException();", claim, StringComparison.Ordinal);
        Assert.Matches(@"catch \(PortabilityBusyException\)\s*\{\s*ShowNotice\(DataPortability\.BusyNotice\);", work);
        Assert.Matches(@"catch \(PortabilityBusyException\)\s*\{\s*status\(string\.Empty\);\s*notice\(DataPortability\.BusyNotice\);", Code(Path.Join(Windows, "MainWindow.Portability.cs")));

        // A backup and an export save the note being edited first, so they hold what is on screen.
        Assert.Matches(@"public async Task<BackupCounts> Backup\([^)]*\)\s*\{\s*_ = saveOpenNote\(\);", Portability);

        // An unfinished backup leaves no empty file where the save dialog made one, and never deletes a file with content.
        Assert.Matches(@"catch \(Exception ex\) when \(ex is OperationCanceledException or PortabilityException\)\s*\{\s*RemoveEmpty\(file\);\s*throw;", Body(Portability, "Backup"));
        Assert.Contains("if (new FileInfo(file) is { Exists: true, Length: 0 })", Body(Portability, "RemoveEmpty"), StringComparison.Ordinal);
        Assert.Matches(@"public Task<ExportSummary\?> Export\([^)]*\)\s*\{\s*_ = saveOpenNote\(\);", Portability);
    }

    [Fact]
    public void Automatic_backups_go_to_the_chosen_folder_read_again_when_it_changes_and_a_fall_back_is_said()
    {
        // #233: the stored folder reaches the writer (whose folders, pruning and fall-back are tested in Infrastructure);
        // the newest-backup cache holds for the folder it was read from only, so a new folder is read and one with none
        // has a backup due; a backup that fell back is traced apart and said in Settings while that folder is chosen.
        string due = Body(Portability, "BackupIfDue");
        Assert.Contains("AutomaticBackupWriter.BackupIfDue(database, paths, folder, frequency, BuildVersion, TimeProvider.System)", due, StringComparison.Ordinal);
        Assert.Contains("(NewestAutomaticBackup, _newestFor) = (check.Newest, folder);", due, StringComparison.Ordinal);
        Assert.Matches(@"if \(check\.Written\)\s*\{\s*UnavailableBackupFolder = check\.FellBack \? folder : null;", due);
        Assert.Contains("AutomaticBackups.FolderFor(picked, paths.Root, paths.BackupsDirectory)", Portability, StringComparison.Ordinal);

        string check = Body(App, "BackupIfDue");
        Assert.Contains("string folder = preferences.BackupFolder;", check, StringComparison.Ordinal);
        Assert.Contains("\"Noto.Backup automatic written fell-back=default\"", check, StringComparison.Ordinal);

        string show = Body(Code(Path.Join(Windows, "SettingsPage.xaml.cs")), "Show");
        Assert.Contains("ShowNotice(folder.Length > 0 && context.Portability.UnavailableBackupFolder == folder ? BackupFolderUnavailable : null);", show, StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_opens_in_the_chosen_backup_folder_while_it_is_there_and_a_manual_backup_still_asks_where()
    {
        // #233: Windows' own open picker can only start in a known location, so the Windows App SDK's opens in the chosen
        // folder; with none chosen, or one that is gone, the picker is Windows' own in Documents, as before.
        string restore = Data[Index(Data, "private async void OnRestoreClick")..Index(Data, "private async void OnExportClick")];
        Assert.Contains("data.PickBackup(_context!.Preferences.BackupFolder)", restore, StringComparison.Ordinal);

        string pick = Body(Portability, "PickBackup");
        Assert.Contains("if (backupFolder.Length > 0 && Directory.Exists(backupFolder))", pick, StringComparison.Ordinal);
        Assert.Contains("new Microsoft.Windows.Storage.Pickers.FileOpenPicker(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(window()))", pick, StringComparison.Ordinal);
        Assert.Contains("SuggestedFolder = backupFolder,", pick, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(pick, Regex.Escape("FileTypeFilter.Add(BackupManifest.Extension);")));
        Assert.Contains("SuggestedStartLocation = PickerLocationId.DocumentsLibrary", pick, StringComparison.Ordinal);

        // Back up... is unchanged: the save picker, wherever the user chooses.
        Assert.Contains("if (await data.PickBackupDestination() is not { } file)", Data, StringComparison.Ordinal);
        Assert.DoesNotContain("BackupFolder", Body(Portability, "PickBackupDestination"), StringComparison.Ordinal);
    }

    [Fact]
    public void Results_are_said_politely_and_failures_assertively()
    {
        XDocument settings = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));
        XDocument window = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));

        Assert.Equal("Polite", (string?)Named(settings, "DataStatusText").Attribute("AutomationProperties.LiveSetting"));
        Assert.Equal("Assertive", (string?)Named(settings, "SettingsNoticeText").Attribute("AutomationProperties.LiveSetting"));
        Assert.Equal("Info", (string?)Named(window, "StatusText").Attribute("Severity")); // a Notice: Info is polite, Error assertive (ComponentGuardTests)
        Assert.Equal("Info", (string?)Named(window, "NoteStatusText").Attribute("Severity"));
        Assert.Equal("Progress", (string?)Named(settings, "DataProgressBar").Attribute("AutomationProperties.Name"));

        // A result is never in the error colour.
        Assert.All(new[] { Named(settings, "DataStatusText"), Named(window, "StatusText"), Named(window, "NoteStatusText") },
            e => Assert.DoesNotContain("Notice", (string?)e.Attribute("Style") ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void A_folder_and_a_card_export_from_their_menus()
    {
        string main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
        Assert.Contains("ExportFromMenu(new Infrastructure.Portability.ExportScope.Folder(folder.Id), fromStack: false)", main, StringComparison.Ordinal);
        Assert.Contains("ExportFromMenu(new Infrastructure.Portability.ExportScope.Note(card.Id), fromStack: true)", main, StringComparison.Ordinal);
    }

    private static XElement Named(XDocument document, string name) =>
        document.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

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
