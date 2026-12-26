using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Editing;
using Noto.Core.Notes;
using Windows.Foundation;

namespace Noto;

/// <summary>
/// The quick-formatting toolbar (F8, #151): shown above selected text, once a selection is made with the pointer or
/// the keys, and gone when the selection is. Its buttons run the same commands as the keys and the Format menu
/// (ADR-017 §3), and never take focus from the text. Settings can turn it off.
/// </summary>
public sealed partial class NoteEditorHost
{
    /// <summary>The space between the toolbar and the selected text.</summary>
    private const double ToolbarGap = 4;

    // The toolbar's width with every button in one row; measured once, as nothing in it changes size.
    private double _toolbarRow;

    // The left button is down in the text: a selection is still being made, and the toolbar waits for it.
    private bool _selecting;

    /// <summary>Where the toolbar shows on a selection, or that it does not (the setting <c>editor.format-toolbar-placement</c>); set by the app.</summary>
    internal static FormatToolbarPlacement FormatToolbarPlacement { get; set; } = FormatToolbarPlacement.Above;

    /// <summary>Called once the editor's events are wired.</summary>
    private void AttachToolbar()
    {
        NoteEditor.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) =>
        {
            _selecting = true;
            HideToolbar();
        }), handledEventsToo: true);
        NoteEditor.LostFocus += (_, _) => HideToolbar();
        NoteEditor.EffectiveViewportChanged += (_, _) => PlaceToolbar();
        Unloaded += (_, _) => HideToolbar();
    }

    /// <summary>The selection changed by the keys, or by a command: the toolbar follows it, or goes with it.</summary>
    private void OnSelectionForToolbar()
    {
        if (!_selecting)
        {
            ShowToolbar();
        }
    }

    private void ShowToolbar()
    {
        // Code and plain text have nothing to format (#195).
        if (FormatToolbarPlacement == FormatToolbarPlacement.Off || _mode != NoteMode.Markdown || _selection.IsCaret || NoteEditor.FocusState == FocusState.Unfocused)
        {
            HideToolbar();
            return;
        }

        FormatBar.IsOpen = true;
        PlaceToolbar();
    }

    private void HideToolbar() => FormatBar.IsOpen = false;

    /// <summary>
    /// On the chosen side of the selection, inside the editor's width: above its first line or below its last, the other
    /// side when there is no room on the chosen one (<see cref="FormatToolbarLayout.Side"/>). RichEdit's client
    /// coordinates start inside the border and padding, and scroll with the note.
    /// </summary>
    private void PlaceToolbar()
    {
        if (!FormatBar.IsOpen)
        {
            return;
        }

        NoteEditor.Document.Selection.GetRect(PointOptions.ClientCoordinates, out Rect selected, out _);
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        int buttons = FormatButtons.Children.Count;

        if (_toolbarRow == 0)
        {
            FormatButtons.MaximumRowsOrColumns = buttons;
            FormatToolbar.Measure(unbounded);
            _toolbarRow = FormatToolbar.DesiredSize.Width;
        }

        FormatButtons.MaximumRowsOrColumns = FormatToolbarLayout.Columns(buttons, _toolbarRow, ActualWidth);
        FormatToolbar.Measure(unbounded);
        Size bar = FormatToolbar.DesiredSize;

        double left = selected.X + NoteEditor.BorderThickness.Left + NoteEditor.Padding.Left;
        double top = selected.Y - ScrolledBy + NoteEditor.BorderThickness.Top + NoteEditor.Padding.Top;
        double above = top - bar.Height - ToolbarGap;
        double below = top + selected.Height + ToolbarGap;
        GeneralTransform toWindow = TransformToVisual(null);
        bool roomAbove = toWindow.TransformPoint(new Point(0, above)).Y >= 0;
        bool roomBelow = XamlRoot is null || toWindow.TransformPoint(new Point(0, below + bar.Height)).Y <= XamlRoot.Size.Height;

        FormatBar.HorizontalOffset = Math.Max(0, Math.Min(left, ActualWidth - bar.Width));
        FormatBar.VerticalOffset = FormatToolbarLayout.Side(FormatToolbarPlacement, roomAbove, roomBelow) == FormatToolbarSide.Below ? below : above;
    }

    private void OnToolbarClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name } && Enum.TryParse(name, out EditorCommand command))
        {
            _ = Run(command);
            ShowToolbar();
        }
    }
}
