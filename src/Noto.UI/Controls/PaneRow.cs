using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>
/// One place to go in the pane beside a surface: an icon and a name. The one shown now is a card on the pane with its icon in
/// the accent and its name stronger, so it is told by more than a colour.
/// </summary>
public sealed partial class PaneRow : ListViewItem
{
    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(PaneRow), new PropertyMetadata(string.Empty));

    /// <summary>The icon before the name (Tokens/Icons.xaml).</summary>
    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }
}
