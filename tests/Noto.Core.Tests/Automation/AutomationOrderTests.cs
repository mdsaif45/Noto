using Noto.Core.Automation;
using Xunit;

namespace Noto.Core.Tests.Automation;

/// <summary>Links and commands wait for the notes asked for before them (#400).</summary>
public sealed class AutomationOrderTests
{
    private static readonly AutomationRequest Leave = new AutomationRequest.ShowFolders();

    // The window's low-priority queue: what is in it runs later, first in first out.
    private readonly Queue<Action> _later = new();
    private readonly List<string> _done = [];
    private readonly AutomationOrder _queue;

    public AutomationOrderTests() => _queue = new AutomationOrder(request => _done.Add(request.GetType().Name));

    [Fact]
    public void Requests_wait_for_the_start_and_are_then_done_in_order()
    {
        _queue.Add(Leave);
        _queue.Add(new AutomationRequest.NewFolder("A"));
        Assert.Empty(_done);

        _queue.Start();

        Assert.Equal(["ShowFolders", "NewFolder"], _done);
    }

    [Fact]
    public void A_request_waits_until_both_of_two_queued_notes_are_made()
    {
        _queue.Start();
        QueueNote("first note");
        _queue.Add(Leave);
        QueueNote("second note");

        RunNext();
        Assert.Equal(["first note"], _done);

        RunNext();
        Assert.Equal(["first note", "second note", "ShowFolders"], _done);
    }

    [Fact]
    public void A_request_waits_for_a_note_queued_by_the_step_before_it()
    {
        // The folder chooser: its queued step enters the folder, then queues the note itself.
        _queue.Start();
        _queue.QueueNote(Later, () =>
        {
            _done.Add("folder entered");
            QueueNote("note");
        });
        _queue.Add(Leave);

        RunNext();
        Assert.Equal(["folder entered"], _done);

        RunNext();
        Assert.Equal(["folder entered", "note", "ShowFolders"], _done);
    }

    [Fact]
    public void A_note_that_fails_does_not_hold_the_requests_after_it()
    {
        _queue.Start();
        _queue.QueueNote(Later, () => throw new InvalidOperationException());
        _queue.Add(Leave);

        Assert.Throws<InvalidOperationException>(RunNext);

        Assert.Equal(["ShowFolders"], _done);
    }

    [Fact]
    public void A_note_that_could_not_be_queued_does_not_hold_the_requests_after_it()
    {
        _queue.Start();
        _queue.QueueNote(_ => false, () => _done.Add("note"));

        _queue.Add(Leave);

        Assert.Equal(["ShowFolders"], _done);
    }

    private bool Later(Action work)
    {
        _later.Enqueue(work);
        return true;
    }

    private void QueueNote(string name) => _queue.QueueNote(Later, () => _done.Add(name));

    private void RunNext() => _later.Dequeue()();
}
