using Noto.Infrastructure.Portability;
using Xunit;

namespace Noto.Infrastructure.Tests.Portability;

/// <summary>
/// A move another process blocks for a moment is tried again; a real failure still fails (#280). The hold is simulated
/// by a move that fails as a held file does for its first attempts, so no timing is involved; the last test holds a real file.
/// </summary>
public sealed class TransientMoveTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("noto-transient-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_move_blocked_for_a_moment_is_tried_again_until_it_succeeds()
    {
        // The hold is simulated, not timed: a real handle released by a timer made this test flaky under load.
        int attempts = 0;
        string work = Path.Join(_root, "export.partial");
        string final = Path.Join(_root, "export");
        Directory.CreateDirectory(work);
        File.WriteAllText(Path.Join(work, "note.md"), "text");

        TransientMove.Run(() =>
        {
            if (++attempts <= 3)
            {
                throw new IOException("The process cannot access the file because it is being used by another process.");
            }

            Directory.Move(work, final);
        });

        Assert.Equal(4, attempts);
        Assert.True(File.Exists(Path.Join(final, "note.md")));
        Assert.False(Directory.Exists(work));
    }

    [Fact]
    public void An_access_denied_is_tried_again_too()
    {
        int attempts = 0;

        TransientMove.Run(() =>
        {
            if (++attempts == 1)
            {
                throw new UnauthorizedAccessException();
            }
        });

        Assert.Equal(2, attempts);
    }

    [Fact]
    public void A_missing_source_fails_at_once_without_waiting()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        Assert.Throws<DirectoryNotFoundException>(() => TransientMove.Run(() => Directory.Move(Path.Join(_root, "none"), Path.Join(_root, "to"))));
        Assert.True(watch.ElapsedMilliseconds < 1000, $"waited {watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void A_hold_that_never_ends_is_reported_as_the_move_failed()
    {
        string work = Path.Join(_root, "held.partial");
        Directory.CreateDirectory(work);
        string file = Path.Join(work, "note.md");
        File.WriteAllText(file, "text");

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<Exception>(() => TransientMove.Run(() => Directory.Move(work, Path.Join(_root, "never"))));
        }

        Assert.True(Directory.Exists(work));
    }
}
