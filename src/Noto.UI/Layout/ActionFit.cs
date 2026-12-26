namespace Noto.UI.Layout;

/// <summary>Which actions of a bar fit in the room it has; the others go to its More menu. Pure, so it is unit tested.</summary>
public static class ActionFit
{
    /// <summary>
    /// For each action, whether it goes to More. The lowest priority goes first and, among equals, the last one. An action
    /// 0 wide is not shown at all: it takes no room and never goes to More.
    /// </summary>
    /// <param name="widths">Each action's own width.</param>
    /// <param name="priorities">Each action's priority: a higher one stays longer.</param>
    /// <param name="spacing">The room between two actions.</param>
    /// <param name="more">The width of the More button, needed as soon as one action is in it.</param>
    /// <param name="available">The room the bar has.</param>
    public static bool[] Overflowed(IReadOnlyList<double> widths, IReadOnlyList<int> priorities, double spacing, double more, double available)
    {
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(priorities);

        bool[] overflowed = new bool[widths.Count];

        while (Total() > available)
        {
            int next = -1;

            for (int i = 0; i < widths.Count; i++)
            {
                if (widths[i] > 0 && !overflowed[i] && (next < 0 || priorities[i] <= priorities[next]))
                {
                    next = i;
                }
            }

            if (next < 0)
            {
                break;
            }

            overflowed[next] = true;
        }

        return overflowed;

        double Total()
        {
            double total = 0;
            int shown = 0;

            for (int i = 0; i < widths.Count; i++)
            {
                if (widths[i] > 0 && !overflowed[i])
                {
                    total += widths[i];
                    shown++;
                }
            }

            if (Array.IndexOf(overflowed, true) >= 0)
            {
                total += more;
                shown++;
            }

            return total + (spacing * Math.Max(0, shown - 1));
        }
    }
}
