namespace Noto.Core.Automation;

/// <summary>
/// The order links and command-line verbs are done in (#400). A new note is made a moment after it is asked for, in the
/// folder open then, so a request that could leave that folder waits until every note asked for before it is made.
/// </summary>
/// <remarks>Used from one thread, the window's.</remarks>
public sealed class AutomationOrder(Action<AutomationRequest> run)
{
    private readonly Queue<AutomationRequest> _requests = new();
    private bool _started;

    // A count, not a flag: a shortcut's note can be queued while a link's is, and the first one made must not let a
    // request run before the second.
    private int _notesToMake;

    /// <summary>Does the request now, or once the queue has started and the notes and requests before it are done.</summary>
    public void Add(AutomationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        _requests.Enqueue(request);
        RunWaiting();
    }

    /// <summary>The window can do requests from now on: those that came before are done, in order.</summary>
    public void Start()
    {
        _started = true;
        RunWaiting();
    }

    /// <summary>
    /// Queues the making of a note with <paramref name="enqueue"/>, which says whether it will run it. Requests wait until
    /// it has run, even when it fails.
    /// </summary>
    public void QueueNote(Func<Action, bool> enqueue, Action make)
    {
        ArgumentNullException.ThrowIfNull(enqueue);
        ArgumentNullException.ThrowIfNull(make);

        _notesToMake++;
        bool queued = enqueue(() =>
        {
            try
            {
                make();
            }
            finally
            {
                _notesToMake--;
                RunWaiting();
            }
        });

        if (!queued)
        {
            _notesToMake--;
        }
    }

    private void RunWaiting()
    {
        while (_started && _notesToMake == 0 && _requests.TryDequeue(out AutomationRequest? request))
        {
            run(request);
        }
    }
}
