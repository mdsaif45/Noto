using System.Globalization;

namespace Noto.Core.Themes;

/// <summary>
/// A theme's colours for one mode, resolved over Noto's own, and the readability rules every theme is held to (ADR-023
/// §2, §4, §5; #269). Pure: the caller gives Noto's own colours, read from the design system, so the same rules measure a
/// theme at install, a theme at load, and Noto's own colours in the design system's guard.
/// </summary>
/// <remarks>
/// A palette is keyed by <see cref="ThemeFile.ColourKeys"/> plus the derived states (<see cref="Hover"/>,
/// <see cref="Pressed"/>, <see cref="Selected"/>, <see cref="CardHover"/>), the control, border and accent states
/// derived from them (§2, design system v2), and the fixed focus ring's two tones (<see cref="Focus"/>,
/// <see cref="FocusInner"/>), which no theme sets.
/// </remarks>
public static class ThemePalette
{
    /// <summary>A row under the pointer: the background 4 % of the way to the text.</summary>
    public const string Hover = "hover";

    /// <summary>A pressed row: the background 10 % of the way to the text.</summary>
    public const string Pressed = "pressed";

    /// <summary>The selected row: the background 8 % of the way to the text.</summary>
    public const string Selected = "selected";

    /// <summary>A card under the pointer: the card 2.5 % of the way to the text.</summary>
    public const string CardHover = "cardHover";

    /// <summary>The focus ring's outer tone: fixed, never a theme's.</summary>
    public const string Focus = "focus";

    /// <summary>The focus ring's inner tone: fixed, never a theme's.</summary>
    public const string FocusInner = "focusInner";

    /// <summary>A selected icon toggle under the pointer: the background 14 % (light) or 15 % (dark) of the way to the text.</summary>
    public const string SelectedHover = "selectedHover";

    /// <summary>A selected icon toggle pressed: the background 17 % (light) or 19 % (dark) of the way to the text.</summary>
    public const string SelectedPressed = "selectedPressed";

    /// <summary>A button's or drop-down's face: the background 6 % toward the text in light, the card 8 % toward it in dark, so a control shows on both.</summary>
    public const string Control = "control";

    /// <summary>A control under the pointer: the control 6 % toward the text.</summary>
    public const string ControlHover = "controlHover";

    /// <summary>A control pressed: the control 11 % toward the text.</summary>
    public const string ControlPressed = "controlPressed";

    /// <summary>A disabled control: the background halfway to the card.</summary>
    public const string ControlDisabled = "controlDisabled";

    /// <summary>A text field's or drop-down's outline: the card's least mix toward the text that reads 3:1 on the card, the background and a control.</summary>
    public const string BorderControl = "borderControl";

    /// <summary>A floating surface's hairline: the card 16 % toward the text.</summary>
    public const string BorderElevated = "borderElevated";

    /// <summary>The drawer's edge: the background's least mix toward the text that reads 2.2:1 on the background.</summary>
    public const string Edge = "edge";

    /// <summary>A primary button, filled with the text colour, under the pointer: the text 12 % toward the background.</summary>
    public const string ActionHover = "actionHover";

    /// <summary>A primary button pressed: the text 22 % toward the background.</summary>
    public const string ActionPressed = "actionPressed";

    /// <summary>What the New button and a switch that is on are filled with: the accent, when a theme sets one.</summary>
    public const string AccentFill = "accentFill";

    /// <summary>The accent fill under the pointer: 8 % toward the colour opposite <see cref="OnAccent"/>.</summary>
    public const string AccentHover = "accentHover";

    /// <summary>The accent fill pressed: 16 % toward the colour opposite <see cref="OnAccent"/>.</summary>
    public const string AccentPressed = "accentPressed";

    /// <summary>The text on the accent fill: white or black, whichever reads better (white on a tie), so at least 4.58:1.</summary>
    public const string OnAccent = "onAccent";

    /// <summary>The selected text's fill: the accent fill at 35 % alpha.</summary>
    public const string Selection = "selection";

    /// <summary>Every key a palette of Noto's own must hold.</summary>
    public static IReadOnlyList<string> Keys { get; } =
    [
        .. ThemeFile.ColourKeys, Hover, Pressed, Selected, CardHover, Focus, FocusInner,
        SelectedHover, SelectedPressed, Control, ControlHover, ControlPressed, ControlDisabled, BorderControl, BorderElevated, Edge,
        ActionHover, ActionPressed, AccentFill, AccentHover, AccentPressed, OnAccent, Selection,
    ];

    private static readonly Pair[] Pairs = [.. Table()];

    // §5: drawn only inside a note, so laid over the card into one opaque colour the editor's RTF can use.
    private static readonly string[] Flattened = ["code", "highlight"];

    /// <summary>
    /// The palette a mode is drawn in: <paramref name="own"/> (Noto's own, every <see cref="Keys"/>) with the theme's
    /// <paramref name="set"/> over it. <c>code</c> and <c>highlight</c> are flattened over the card (§5); the states are
    /// derived from the background, card and text whenever the theme sets one of them (§2), so a partial theme is coherent.
    /// </summary>
    public static Dictionary<string, ThemeColor> Resolve(IReadOnlyDictionary<string, ThemeColor> own, IReadOnlyDictionary<string, ThemeColor> set)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(set);

        var palette = new Dictionary<string, ThemeColor>(own);
        foreach ((string key, ThemeColor colour) in set)
        {
            palette[key] = colour;
        }

        foreach (string flattened in Flattened.Where(set.ContainsKey))
        {
            palette[flattened] = set[flattened].Over(palette["card"]);
        }

        if (set.ContainsKey("background") || set.ContainsKey("card") || set.ContainsKey("text"))
        {
            ThemeColor text = palette["text"];
            palette[Hover] = palette["background"].Toward(text, 0.04);
            palette[Selected] = palette["background"].Toward(text, 0.08);
            palette[Pressed] = palette["background"].Toward(text, 0.10);
            palette[CardHover] = palette["card"].Toward(text, 0.025);
            DeriveNeutrals(palette);
        }

        if (set.TryGetValue("accent", out ThemeColor accent))
        {
            DeriveAccent(palette, accent);
        }

        return palette;
    }

    /// <summary>
    /// Every pair of <paramref name="palette"/> below its minimum in <paramref name="mode"/> (§4), in the table's order.
    /// The accent is measured only when <paramref name="accent"/>: otherwise it is the user's Windows accent, which is not
    /// a theme's, nor Noto's, to measure.
    /// </summary>
    public static IReadOnlyList<ThemeFailure> Measure(IReadOnlyDictionary<string, ThemeColor> palette, ThemeMode mode, bool accent)
    {
        ArgumentNullException.ThrowIfNull(palette);

        var failures = new List<ThemeFailure>();
        foreach (Pair pair in Pairs.Where(p => accent || p.Fore != "accent"))
        {
            ThemeColor back = pair.Under is null ? palette[pair.Back] : palette[pair.Back].Over(palette[pair.Under]);
            double ratio = pair.Fore == Focus
                ? Math.Max(ThemeColor.Contrast(palette[Focus], back), ThemeColor.Contrast(palette[FocusInner], back))
                : ThemeColor.Contrast(palette[pair.Fore], back);

            if (ratio < pair.Minimum)
            {
                failures.Add(new ThemeFailure(
                    string.Create(CultureInfo.InvariantCulture, $"{pair.Words} is {Math.Floor(ratio * 10) / 10:0.0}:1 in {Of(mode)}; it needs {pair.Minimum:0.#}:1"),
                    [.. DependsOn(pair.Fore), .. DependsOn(pair.Back), .. DependsOn(pair.Under)]));
            }
        }

        // The mode is honest: light draws dark text on a lighter background, dark the reverse, as the native controls
        // Noto does not restyle do.
        bool lighter = palette["background"].Luminance > palette["text"].Luminance;
        if (lighter != (mode == ThemeMode.Light))
        {
            failures.Add(new ThemeFailure($"In {Of(mode)}, the background must be {(mode == ThemeMode.Light ? "lighter" : "darker")} than the text", ["text", "background"]));
        }

        return failures;
    }

    /// <summary>
    /// What a load draws (§4): the theme's <paramref name="set"/> for <paramref name="mode"/>, with each colour that makes
    /// a pair fail dropped for Noto's own, the foreground first, then the background, measured again after each. It
    /// ends: Noto's own colours pass every pair, so at worst the mode is entirely Noto's.
    /// </summary>
    /// <returns>The palette to draw, what is left of the theme's colours, and how many were dropped.</returns>
    public static (Dictionary<string, ThemeColor> Palette, Dictionary<string, ThemeColor> Kept, int Dropped) Fallback(
        IReadOnlyDictionary<string, ThemeColor> own, IReadOnlyDictionary<string, ThemeColor> set, ThemeMode mode)
    {
        var kept = new Dictionary<string, ThemeColor>(set);
        int dropped = 0;

        while (true)
        {
            Dictionary<string, ThemeColor> palette = Resolve(own, kept);
            string? drop = Problems(palette, kept, mode).Select(f => f.Properties.FirstOrDefault(kept.ContainsKey)).FirstOrDefault();
            if (drop is null)
            {
                return (palette, kept, dropped);
            }

            kept.Remove(drop);
            dropped++;
        }
    }

    /// <summary>The failures of a theme's colours (§4): those a colour the theme sets takes part in.</summary>
    public static IEnumerable<ThemeFailure> Problems(IReadOnlyDictionary<string, ThemeColor> palette, IReadOnlyDictionary<string, ThemeColor> set, ThemeMode mode)
    {
        ArgumentNullException.ThrowIfNull(set);

        return Measure(palette, mode, set.ContainsKey("accent")).Where(f => f.Properties.Any(set.ContainsKey));
    }

    /// <summary>The control, border and selected-toggle states, from the background, card and text (§2): a theme that sets one of them stays coherent.</summary>
    private static void DeriveNeutrals(Dictionary<string, ThemeColor> palette)
    {
        ThemeColor background = palette["background"], card = palette["card"], text = palette["text"];
        bool light = background.Luminance > text.Luminance;

        palette[SelectedHover] = background.Toward(text, light ? 0.14 : 0.15);
        palette[SelectedPressed] = background.Toward(text, light ? 0.17 : 0.19);

        ThemeColor control = light ? background.Toward(text, 0.06) : card.Toward(text, 0.08);
        palette[Control] = control;
        palette[ControlHover] = control.Toward(text, 0.06);
        palette[ControlPressed] = control.Toward(text, 0.11);
        palette[ControlDisabled] = background.Toward(card, 0.5);
        palette[BorderElevated] = card.Toward(text, 0.16);
        palette[BorderControl] = LeastMix(card, text, 3.05, card, background, control);
        palette[Edge] = LeastMix(background, text, 2.2, background);
        palette[ActionHover] = text.Toward(background, 0.12);
        palette[ActionPressed] = text.Toward(background, 0.22);
    }

    /// <summary>The accent fill and its states and text, from the accent a theme sets (§5): the accent is the fill, and white or black is the text on it.</summary>
    private static void DeriveAccent(Dictionary<string, ThemeColor> palette, ThemeColor accent)
    {
        ThemeColor white = new(255, 255, 255), black = new(0, 0, 0);
        ThemeColor on = ThemeColor.Contrast(white, accent) >= ThemeColor.Contrast(black, accent) ? white : black;
        ThemeColor opposite = on == white ? black : white;

        palette[AccentFill] = accent.Opaque;
        palette[AccentHover] = accent.Opaque.Toward(opposite, 0.08);
        palette[AccentPressed] = accent.Opaque.Toward(opposite, 0.16);
        palette[OnAccent] = on;

        // An editor draws its selection solid, whatever its alpha, with white text on it (measured): the accent, as dark as that needs.
        palette[Selection] = LeastMix(accent.Opaque, black, 4.5, white);
    }

    /// <summary>The least mix of <paramref name="from"/> toward <paramref name="toward"/>, in whole percents, that reads <paramref name="minimum"/>:1 on each of <paramref name="backs"/>.</summary>
    private static ThemeColor LeastMix(ThemeColor from, ThemeColor toward, double minimum, params ThemeColor[] backs)
    {
        for (int percent = 0; percent <= 100; percent++)
        {
            ThemeColor mix = from.Toward(toward, percent / 100.0);
            if (backs.All(b => ThemeColor.Contrast(mix, b) >= minimum))
            {
                return mix;
            }
        }

        return toward;
    }

    private static string Of(ThemeMode mode) => mode == ThemeMode.Light ? "light" : "dark";

    /// <summary>The theme's properties a palette key is made from: a derived state from the background, card and text.</summary>
    private static string[] DependsOn(string? key) => key switch
    {
        null or Focus => [],
        Hover or Pressed or Selected or CardHover or SelectedHover or SelectedPressed or Control or ControlHover or ControlPressed
            or ControlDisabled or BorderControl or BorderElevated or Edge or ActionHover or ActionPressed => ["text", "background", "card"],
        AccentFill or AccentHover or AccentPressed or OnAccent or Selection => ["accent"],
        "code" or "highlight" => [key, "card"],
        _ => [key],
    };

    /// <summary>§4's table: text 4.5:1, non-text 3:1, disabled text 2:1.</summary>
    private static IEnumerable<Pair> Table()
    {
        const double Text = 4.5, NonText = 3, Disabled = 2;

        foreach ((string back, string words) in new[] { ("background", "the background"), ("card", "a card"), (CardHover, "a card under the pointer"), (Hover, "a row under the pointer"), (Pressed, "a pressed row"), (Selected, "the selected row") })
        {
            yield return new("text", back, null, Text, $"Text on {words}");
        }

        yield return new("textSecondary", "background", null, Text, "Secondary text on the background");
        yield return new("textSecondary", "card", null, Text, "Secondary text on a card");
        yield return new("link", "card", null, Text, "A link on a card");
        yield return new("quote", "card", null, Text, "A quote on a card");
        yield return new("danger", "background", null, Text, "A warning on the background");
        yield return new("text", "code", null, Text, "Text on code");
        yield return new("highlightText", "highlight", null, Text, "Highlighted text on its highlight");

        for (int n = 1; n <= ThemeFile.Notes.Count; n++)
        {
            foreach ((string fore, string words) in new[] { ("text", "Text"), ("textSecondary", "Secondary text"), ("link", "A link") })
            {
                yield return new(fore, $"note{n}.tint", "card", Text, $"{words} on note colour {n} on a card");
                yield return new(fore, $"note{n}.tint", CardHover, Text, $"{words} on note colour {n} on a card under the pointer");
            }
        }

        yield return new("checkmark", "card", null, NonText, "A task's checkbox on a card");
        yield return new("accent", "background", null, NonText, "The accent on the background");
        yield return new("accent", Selected, null, NonText, "The accent on the selected row");

        for (int n = 1; n <= ThemeFile.Notes.Count; n++)
        {
            yield return new($"note{n}.marker", "card", null, NonText, $"Note colour {n}'s marker on a card");
        }

        foreach ((string back, string words) in new[] { ("background", "the background"), ("card", "a card"), (Hover, "a row under the pointer"), (Pressed, "a pressed row"), (Selected, "the selected row") })
        {
            yield return new(Focus, back, null, NonText, $"The focus ring on {words}");
        }

        yield return new("textDisabled", "background", null, Disabled, "Disabled text on the background");
    }

    /// <summary>One rule: <paramref name="Fore"/> on <paramref name="Back"/> (laid over <paramref name="Under"/>, for a tint).</summary>
    private sealed record Pair(string Fore, string Back, string? Under, double Minimum, string Words);
}

/// <summary>A readability rule a palette breaks (ADR-023 §4).</summary>
/// <param name="Reason">In words, for the person who wrote the theme: <i>Secondary text on a card is 3.1:1 in dark; it needs 4.5:1</i>.</param>
/// <param name="Properties">The theme properties the pair is made of, foreground first: what a load drops, in order.</param>
public sealed record ThemeFailure(string Reason, IReadOnlyList<string> Properties);
