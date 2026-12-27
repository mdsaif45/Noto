using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>
/// A choice of two to four short names, all of them shown: a track with the chosen one raised on it. One stop for Tab, the
/// arrow keys move the choice, and a screen reader hears a list with one of its items selected. A longer choice, or one whose
/// names are long, is a <see cref="ComboBox"/>.
/// </summary>
public sealed partial class SegmentedChoice : ListView
{
    public SegmentedChoice()
    {
        // The segments take the focus, not the track.
        IsTabStop = false;
        SelectionMode = ListViewSelectionMode.Single;
        SingleSelectionFollowsFocus = true;
    }
}
