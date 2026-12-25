using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Notes;
using Windows.UI;

namespace Noto;

/// <summary>
/// The editor's surface (ADR-017, ADR-011, 2026-12-02): a coloured card is that colour whether it is read or edited, so
/// the editor's own background is the card's effective colour, <see cref="NoteSurface"/>'s, not the plain card fill the
/// editor drew before, which showed as a card-coloured box inside the tint. ADR-017 hides markup by drawing it in the
/// surface's own colour, so <see cref="EditorPalette.Surface"/> is that colour too.
/// </summary>
public sealed partial class NoteEditorHost
{
    private string? _colorKey;
    private NoteColorStyle _colorStyle;

    /// <summary>
    /// The one brush the editor is drawn with: its background, and the control's own fill states (hover, focus), which
    /// take their fills from the text control keys, so none of them paints the plain card fill over the card's colour.
    /// Its colour is <see cref="NoteSurface"/>'s.
    /// </summary>
    private readonly SolidColorBrush _surface = new();

    /// <summary>Gives the editor <see cref="_surface"/> for every state it is filled in; once, from the constructor.</summary>
    private void InitSurface()
    {
        foreach (string key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused" })
        {
            NoteEditor.Resources[key] = _surface;
        }

        NoteEditor.Background = _surface;
    }

    /// <summary>
    /// Draws the editor in the card's colour for a note with <paramref name="colorKey"/> (a palette key, or
    /// <see langword="null"/>) in <paramref name="style"/>; the note's markup is restyled when the colour changes. Called
    /// when an editor is attached to a card, when its card's colour changes and when the colour style changes.
    /// </summary>
    internal void ShowColor(string? colorKey, NoteColorStyle style)
    {
        _colorKey = colorKey;
        _colorStyle = style;

        if (ApplySurface() && Note is not null)
        {
            // A key typed just before, not read back yet, would be lost: a long note is restyled by setting its text again.
            Flush();
            RestyleAll();
        }
    }

    /// <summary>
    /// Sets the editor's background from the theme in force now, the note's colour and the style; <see langword="true"/>
    /// when its colour changed. Read from the probes, the theme's own brushes, so a theme switch (<c>RestyleAll</c> runs
    /// on it) takes the new theme's colours. In high contrast the tint and fill have no alpha, so the surface is the
    /// card's: the user's own Window colour, as before.
    /// </summary>
    private bool ApplySurface()
    {
        int index = _colorKey is null ? -1 : NoteColor.Keys.ToList().IndexOf(_colorKey);
        SurfaceColor card = Probe(ProbeCard) ?? SurfaceColor.Opaque(0, 0, 0);
        SurfaceColor? tint = index < 0 ? null : Probe(ProbeFor(index, tints: true));
        SurfaceColor? fill = index < 0 ? null : Probe(ProbeFor(index, tints: false));
        SurfaceColor surface = NoteSurface.Of(_colorStyle, card, tint, fill);
        Color next = Color.FromArgb(255, surface.R, surface.G, surface.B);

        if (_surface.Color == next)
        {
            return false;
        }

        _surface.Color = next;
        return true;
    }

    private Border ProbeFor(int index, bool tints) => index switch
    {
        0 => tints ? ProbeTint1 : ProbeFill1,
        1 => tints ? ProbeTint2 : ProbeFill2,
        2 => tints ? ProbeTint3 : ProbeFill3,
        3 => tints ? ProbeTint4 : ProbeFill4,
        4 => tints ? ProbeTint5 : ProbeFill5,
        _ => tints ? ProbeTint6 : ProbeFill6,
    };

    /// <summary>A probe's colour as it is drawn: the brush's alpha times its opacity (high contrast's brushes are fully transparent by opacity).</summary>
    private static SurfaceColor? Probe(Border probe) => probe.Background is SolidColorBrush solid
        ? new SurfaceColor((byte)Math.Round(solid.Color.A * Math.Clamp(solid.Opacity, 0, 1)), solid.Color.R, solid.Color.G, solid.Color.B)
        : null;
}
