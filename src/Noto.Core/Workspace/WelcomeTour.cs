namespace Noto.Core.Workspace;

/// <summary>The mark beside a line of the welcome: what the line is about. The surface chooses the picture.</summary>
public enum WelcomeMark
{
    Keys,
    App,
    Close,
    Add,
    Pin,
    Order,
    Edit,
    Markup,
    Format,
    Picture,
    Search,
    Folder,
    Backup,
    Export,
    About,
}

/// <summary>One thing a step says. <paramref name="Lead"/>, the words it starts with, stand out, so a step can be read at a glance.</summary>
public sealed record WelcomeLine(WelcomeMark Mark, string Lead, string Rest)
{
    /// <summary>The line as it is read.</summary>
    public string Text => Lead + Rest;
}

/// <summary>One page of the welcome: its title, one line under it, and what it says.</summary>
/// <param name="OffersStartup">The step also offers to start Noto with Windows (#415, ADR-015).</param>
public sealed record WelcomeStep(string Title, string Summary, IReadOnlyList<WelcomeLine> Lines, bool OffersStartup = false);

/// <summary>
/// The welcome's four steps and where the reader is in them (ADR-021).
/// </summary>
/// <remarks>
/// <para>
/// Moving is bounded: <see cref="Back"/> on the first step and <see cref="Next"/> on the last do nothing and say so,
/// so a surface cannot step outside the tour however its buttons are pressed. Finishing is the surface's to do on the
/// last step; the tour only says it is there (<see cref="IsLast"/>).
/// </para>
/// <para>
/// The words are here, not in the surface, so what each step says is tested beside the order of the steps.
/// </para>
/// </remarks>
public sealed class WelcomeTour
{
    private WelcomeTour(IReadOnlyList<WelcomeStep> steps) => Steps = steps;

    /// <summary>The steps, in order.</summary>
    public IReadOnlyList<WelcomeStep> Steps { get; }

    /// <summary>The step shown, from 0.</summary>
    public int Index { get; private set; }

    /// <summary>The step shown.</summary>
    public WelcomeStep Current => Steps[Index];

    /// <summary>Whether this is the first step: there is nothing to go back to.</summary>
    public bool IsFirst => Index == 0;

    /// <summary>Whether this is the last step: the primary action finishes.</summary>
    public bool IsLast => Index == Steps.Count - 1;

    /// <summary>Where the reader is, in words, so it is never shown by colour alone: "Step 2 of 4".</summary>
    public string Progress => $"Step {Index + 1} of {Steps.Count}";

    /// <summary>The primary action's label: Next, and Get started on the last step.</summary>
    public string PrimaryLabel => IsLast ? "Get started" : "Next";

    /// <summary>
    /// The welcome, telling the reader what is true for them: the show/hide shortcut they have, <paramref name="hotkey"/>,
    /// or <see langword="null"/> when it is turned off; and whether one click opens a folder, <paramref name="singleClick"/>.
    /// </summary>
    public static WelcomeTour For(string? hotkey, bool singleClick) => new(
    [
        new(
            "Welcome to Noto",
            "Notes that wait at the edge of your screen.",
            [
                string.IsNullOrWhiteSpace(hotkey)
                    ? new(WelcomeMark.Keys, "Turn on Show and hide Noto", " in Settings to bring Noto up from any app.")
                    : new(WelcomeMark.Keys, $"Press {hotkey}", " in any app to show or hide Noto."),
                new(WelcomeMark.App, "Noto's icon", " in the notification area shows it too."),
                new(WelcomeMark.Close, "Ctrl+W", " puts Noto away. What you write is kept."),
            ]),
        new(
            "Organize",
            "Folders hold your notes.",
            [
                new(WelcomeMark.Add, "Press +", $" at the top of the folder list, or Ctrl+N, to make a folder. {(singleClick ? "Click" : "Double-click")} it, or press Enter, to open it."),
                new(WelcomeMark.App, "In a folder, Ctrl+N", " writes a new note."),
                new(WelcomeMark.Pin, "Right-click", " a folder or a note to pin it to the top, fold a note, or move it to another folder."),
                new(WelcomeMark.Order, "Drag", " to put things in order, or press Ctrl+Alt+Shift+Up or Down."),
            ]),
        new(
            "Write",
            "Every note is a card.",
            [
                new(WelcomeMark.Edit, "Select a card", " to write in it. Noto saves as you type."),
                new(WelcomeMark.Markup, "Markdown works", " as you type: # for a heading, - for a list, **bold** for bold."),
                new(WelcomeMark.Format, "Ctrl+B, Ctrl+I and Ctrl+K", " format text and add links. The Format button has the rest."),
                new(WelcomeMark.Picture, "Paste or drop a picture", " into a note to keep it there."),
                new(WelcomeMark.Search, "Search, or Ctrl+F,", " looks through every note."),
            ]),
        new(
            "Your data",
            "Your notes stay on this PC.",
            [
                new(WelcomeMark.Folder, "No account and no cloud:", " Noto keeps everything in its data folder."),
                new(WelcomeMark.Backup, "Settings > Data", " backs everything up to one file, and restores it."),
                new(WelcomeMark.Export, "Export", " saves every note as Markdown. Import adds Markdown files."),
                new(WelcomeMark.About, "Settings > About", " shows this tour again."),
            ],
            OffersStartup: true),
    ]);

    /// <summary>Moves to the next step.</summary>
    /// <returns>Whether it moved: never past the last step.</returns>
    public bool Next()
    {
        if (IsLast)
        {
            return false;
        }

        Index++;
        return true;
    }

    /// <summary>Moves to the step before.</summary>
    /// <returns>Whether it moved: never before the first step.</returns>
    public bool Back()
    {
        if (IsFirst)
        {
            return false;
        }

        Index--;
        return true;
    }
}
