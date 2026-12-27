namespace Noto.Setup;

/// <summary>
/// How much of the line is filled. Velopack reports nothing while it installs silently, so what it has written is measured
/// against what an install writes. The line never goes back, never stands quite still, and is full only when the install has
/// succeeded, which the window says and not this.
/// </summary>
public sealed class SetupProgress(long expectedBytes)
{
    /// <summary>The most the line shows before the install has ended.</summary>
    public const double Most = 0.95;

    /// <summary>
    /// The files' part of the line. They are a third of the time (measured: 2 of 6 seconds): the Start menu's shortcut, Noto's own
    /// first start and the Apps entry come after them, and none of those can be measured.
    /// </summary>
    private const double Files = 0.7;

    /// <summary>How far the line gets by itself, slowly, when nothing can be measured.</summary>
    private const double Drift = 0.85;

    private const double DriftSeconds = 25;
    private const double AfterFilesSeconds = 4;
    private const double FollowSeconds = 0.35;

    /// <summary>The filled part, 0 to 1.</summary>
    public double Shown { get; private set; }

    /// <summary>Moves the line on by <paramref name="seconds"/>, given what has been written so far.</summary>
    public double Next(double seconds, long writtenBytes)
    {
        if (seconds <= 0)
        {
            return Shown;
        }

        double part = expectedBytes > 0 ? Math.Min(1, Math.Max(0, writtenBytes) / (double)expectedBytes) : 0;
        double measured = Files * part;
        (double end, double pace) = part >= 0.98 && Shown >= Files * 0.95 ? (Most, AfterFilesSeconds) : (Drift, DriftSeconds);
        double drifted = Shown + (Math.Max(0, end - Shown) * (1 - Math.Exp(-seconds / pace)));
        double followed = Shown + ((measured - Shown) * (1 - Math.Exp(-seconds / FollowSeconds)));
        Shown = Math.Min(Most, Math.Max(Shown, Math.Max(drifted, followed)));
        return Shown;
    }
}
