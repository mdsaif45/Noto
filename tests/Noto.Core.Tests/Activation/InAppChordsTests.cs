using Noto.Core.Activation;
using Xunit;

namespace Noto.Core.Tests.Activation;

/// <summary>The chords a global shortcut may not take because Noto answers them in its own window (#272).</summary>
public sealed class InAppChordsTests
{
    [Theory]
    [InlineData("Ctrl+B", "bold")]
    [InlineData("ctrl+shift+p", "insert picture")]
    [InlineData("Shift+Ctrl+P", "insert picture")]
    [InlineData("Ctrl+N", "new note")]
    [InlineData("Ctrl+W", "hide Noto")]
    [InlineData("Ctrl+C", "copy")]
    [InlineData("Alt+P", "pin note")]
    [InlineData("Ctrl+R", "open a search result's first link")]
    [InlineData("shift+ctrl+c", "copy a search result without its first line")]
    public void A_chord_noto_uses_in_its_window_names_its_command(string text, string command) =>
        Assert.Equal(command, InAppChords.CommandFor(HotkeyChord.Parse(text)));

    [Theory]
    [InlineData("Ctrl+Alt+Win+Space")]
    [InlineData("Ctrl+Shift+Win+N")]
    [InlineData("Ctrl+Win+B")]
    [InlineData("Ctrl+Alt+B")]
    [InlineData("Ctrl+Alt+F9")]
    [InlineData("Ctrl+Shift+Q")]
    [InlineData("Ctrl+Shift+Win+R")]
    [InlineData("Alt+R")]
    [InlineData("Ctrl+Alt+R")]
    [InlineData("Alt+Shift+C")]
    public void A_chord_noto_does_not_use_in_its_window_is_free(string text) =>
        Assert.Null(InAppChords.CommandFor(HotkeyChord.Parse(text)));

    [Fact]
    public void No_listed_chord_carries_the_win_key_and_every_one_names_a_command()
    {
        Assert.All(InAppChords.All, e =>
        {
            Assert.False(e.Key.Modifiers.HasFlag(HotkeyModifiers.Win), e.Key.ToString());
            Assert.False(string.IsNullOrWhiteSpace(e.Value), e.Key.ToString());
        });
    }

    [Fact]
    public void The_six_global_defaults_are_never_on_the_list()
    {
        string[] globals = ["Ctrl+Alt+Win+Space", "Ctrl+Shift+Win+N", "Ctrl+Shift+Win+V", "Ctrl+Shift+Win+F", "Ctrl+Shift+Win+S", "Ctrl+Shift+Win+K"];

        Assert.All(globals, g => Assert.Null(InAppChords.CommandFor(HotkeyChord.Parse(g))));
    }
}
