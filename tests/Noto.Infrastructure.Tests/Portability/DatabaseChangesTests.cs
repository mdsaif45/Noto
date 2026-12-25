using Noto.Infrastructure.Portability;
using Xunit;

namespace Noto.Infrastructure.Tests.Portability;

/// <summary>What tells a restore that its safety backup is out of date (#399).</summary>
public sealed class DatabaseChangesTests
{
    [Fact]
    public void A_write_is_seen_once_and_a_backup_is_not_a_write()
    {
        using var workspace = new Workspace();
        var folder = workspace.Folder("Work");
        using var changes = new DatabaseChanges(workspace.Database);

        Assert.False(changes.SinceLastAsked());

        // Backing up reads: were it seen as a change, a restore would back up again without end.
        BackupWriter.Create(workspace.Database, workspace.Paths.AttachmentsDirectory, Path.Join(workspace.Scratch("backups"), "a.notobackup"), "test", Workspace.Time);
        Assert.False(changes.SinceLastAsked());

        workspace.Note(folder, "typed while the backup was written");
        Assert.True(changes.SinceLastAsked());
        Assert.False(changes.SinceLastAsked());
    }
}
