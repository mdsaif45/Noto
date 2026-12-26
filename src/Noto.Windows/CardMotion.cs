using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Noto.Platform.Windows;

namespace Noto;

/// <summary>
/// The note stack's motion (#337): when the card being edited changes, the cards below it move to their new place and
/// the card's content fades in, instead of everything snapping at once.
/// </summary>
/// <remarks>
/// <para>
/// <b>Composition only.</b> A card's size is layout and changes at once, as it always did; what is animated is the
/// <i>look</i> of it: each card below starts where it was (its visual's <c>Translation</c>, the distance back) and
/// settles into its place, and the card's content fades in (<c>Opacity</c>). No <c>Height</c>, <c>Width</c> or margin is
/// ever animated, so no frame costs a layout pass.
/// </para>
/// <para>
/// <b>Not the list's own transitions.</b> A ListView's reposition transitions animate every container whose offset
/// changes, scrolling and recycling included (a recycled container would fly across the stack). This runs only for a
/// change of editing, measured in the stack panel's own coordinates (scroll is not in them), and only for a card that
/// still shows the same item afterwards.
/// </para>
/// <para>
/// <b>Durations, curve and reduced motion</b> are <see cref="ContentMotion"/>'s: the tokens' roles, and Windows'
/// "Animation effects" read at each change. Off, nothing here runs and the cards change as they did. Input and focus are
/// never touched.
/// </para>
/// </remarks>
internal sealed class CardMotion
{
    private readonly ListView _list;
    private readonly ContentMotion _content;

    // The cards in the stack panel before a change: where each was, and which item it showed (a recycled container no
    // longer shows it). Armed until the frame that draws the change.
    private Dictionary<ListViewItem, (object? Card, double Top)>? _before;
    private readonly HashSet<ListViewItem> _moving = [];

    public CardMotion(ListView list, ContentMotion content)
    {
        _list = list ?? throw new ArgumentNullException(nameof(list));
        _content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>Whether a card transition runs now: the same answer as the drawer's.</summary>
    public bool Enabled => _content.Enabled;

    /// <summary>
    /// Before a change in the size of a card: remembers where the realised cards are. The layout that follows starts
    /// them back there and moves them to where they are now.
    /// </summary>
    public void Capture()
    {
        Disarm();

        if (!Enabled)
        {
            Trace.WriteLine("Noto.Motion skipped kind=card reason=animations-off");
            return;
        }

        if (_list.ItemsPanelRoot is not Panel panel)
        {
            return;
        }

        var before = new Dictionary<ListViewItem, (object?, double)>();

        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is ListViewItem item && TopIn(item, panel) is double top)
            {
                before[item] = (item.Content, top);
            }
        }

        _before = before;

        // ponytail: armed until the frame that draws the change, so a change that takes a second layout pass (the
        // editor's height) is followed; a later, unrelated layout is not. Another capture replaces this one and
        // restarts the cards from their layout positions (a card still mid-move snaps back, within a tick).
        _list.LayoutUpdated += OnLayoutUpdated;
        CompositionTarget.Rendering += OnRendering;
    }

    /// <summary>A card's content fades in after its state changed (read view to editor with its bar, or back).</summary>
    public void FadeIn(object card)
    {
        if (!Enabled || _content.Roles is not { } roles
            || _list.ContainerFromItem(card) is not ListViewItem { ContentTemplateRoot: UIElement root })
        {
            return;
        }

        Visual visual = ElementCompositionPreview.GetElementVisual(root);
        Compositor compositor = visual.Compositor;
        visual.StartAnimation(nameof(Visual.Opacity), ContentMotion.Keyframes(compositor, roles.CardFade, _content.CreateEasing(compositor), 0f, 1));
        Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Motion start kind=card-fade ms={roles.CardFade.TotalMilliseconds:F0}"));
    }

    private void OnLayoutUpdated(object? sender, object e)
    {
        if (_before is not { } before || _list.ItemsPanelRoot is not Panel panel || _content.Roles is not { } roles)
        {
            return;
        }

        double limit = _list.ActualHeight;

        foreach (var (item, (card, top)) in before)
        {
            if (!ReferenceEquals(item.Content, card) || TopIn(item, panel) is not double now)
            {
                continue;
            }

            double start = MotionPlan.CardStart(top, now, limit);
            Visual visual = ContentMotion.VisualOf(item);

            if (Math.Abs(start) < 0.01)
            {
                // Moved in an earlier pass of this change and back in place now.
                if (_moving.Remove(item))
                {
                    visual.StopAnimation("Translation.Y");
                    visual.Properties.InsertVector3("Translation", Vector3.Zero);
                }

                continue;
            }

            Compositor compositor = visual.Compositor;
            visual.StartAnimation("Translation.Y", ContentMotion.Keyframes(compositor, roles.CardMove, _content.CreateEasing(compositor), (float)start, 0));
            _moving.Add(item);
        }
    }

    private void OnRendering(object? sender, object e)
    {
        int moving = _moving.Count;
        Disarm();

        if (moving > 0 && _content.Roles is { } roles)
        {
            Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Motion start kind=card-move ms={roles.CardMove.TotalMilliseconds:F0} cards={moving}"));
        }
    }

    private void Disarm()
    {
        _before = null;
        _moving.Clear();
        _list.LayoutUpdated -= OnLayoutUpdated;
        CompositionTarget.Rendering -= OnRendering;
    }

    /// <summary>The card's top in the stack panel's own coordinates, or <see langword="null"/> when it is not in the tree.</summary>
    private static double? TopIn(UIElement item, Panel panel)
    {
        try
        {
            return item.TransformToVisual(panel).TransformPoint(default).Y;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
