using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>
/// One white surface, round and lifted by a soft shadow, around what belongs together: the folders, what is in the Recycle
/// Bin. As tall as its content, and never taller than its place: a list in it then scrolls.
/// </summary>
public sealed partial class Card : ContentControl
{
    public Card()
    {
        IsTabStop = false;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Top;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
    }
}
