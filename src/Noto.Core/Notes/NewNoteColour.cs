namespace Noto.Core.Notes;

/// <summary>
/// The colour a new note starts with (#245, #341; parity J24): the "New note colour" setting resolved to a palette key.
/// </summary>
/// <remarks>
/// <para>
/// The stored setting is <see cref="Random"/> (the default, also what a user who never chose one has), <see cref="None"/>
/// (the empty string, as #245 stored it, so an existing choice is never reinterpreted) or one of
/// <see cref="NoteColor.Keys"/>. Anything else reads as <see cref="Random"/>, as an unreadable setting reads as its
/// default.
/// </para>
/// <para>
/// Pure: the random source is injected as <c>randomIndex</c>, so every outcome is reproducible in a test.
/// </para>
/// </remarks>
public static class NewNoteColour
{
    /// <summary>A palette colour chosen at random for each new note. The default.</summary>
    public const string Random = "random";

    /// <summary>No colour: the empty string, as #245 stored it.</summary>
    public const string None = "";

    /// <summary>Whether <paramref name="setting"/> may be stored: <see cref="Random"/>, <see cref="None"/> or a palette key.</summary>
    public static bool IsValidSetting(string? setting) =>
        setting is not null && (setting.Length == 0 || setting == Random || NoteColor.IsValid(setting));

    /// <summary>
    /// The palette key a new note is stored with, or <see langword="null"/> for none.
    /// </summary>
    /// <param name="setting">The stored setting; <see langword="null"/> or an invalid value reads as <see cref="Random"/>.</param>
    /// <param name="previousKey">
    /// The colour of the newest note in the folder, if any: Random never repeats it, so two notes in a row differ.
    /// </param>
    /// <param name="randomIndex">
    /// Any non-negative number, from the caller's random source; reduced to the colours left to choose from.
    /// </param>
    public static string? Pick(string? setting, string? previousKey, int randomIndex)
    {
        if (setting is { Length: 0 })
        {
            return null;
        }

        if (setting is not null && NoteColor.IsValid(setting))
        {
            return setting;
        }

        // Six keys, so a short copy per new note is simpler than a retry loop.
        string[] choices = [.. NoteColor.Keys.Where(key => !string.Equals(key, previousKey, StringComparison.Ordinal))];

        return choices[Math.Abs(randomIndex % choices.Length)];
    }
}
