using System.Globalization;
using Microsoft.Data.Sqlite;
using Noto.Infrastructure.Storage;

namespace Noto.Infrastructure.Portability;

/// <summary>
/// Whether anything was written to the database since the last time this was asked, by any connection but its own: SQLite's
/// <c>data_version</c>, which is only comparable on one connection, so this holds one open.
/// </summary>
public sealed class DatabaseChanges : IDisposable
{
    private readonly SqliteConnection _connection;
    private long _version;

    /// <summary>Begins to watch <paramref name="database"/>.</summary>
    public DatabaseChanges(NotoDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _connection = database.OpenConnection();
        _version = Version();
    }

    /// <summary>Whether something was committed since the last call, or since this began.</summary>
    public bool SinceLastAsked()
    {
        long version = Version();
        bool changed = version != _version;
        _version = version;
        return changed;
    }

    /// <summary>Lets the connection go.</summary>
    public void Dispose() => _connection.Dispose();

    private long Version()
    {
        using SqliteCommand command = _connection.CreateCommand();
        command.CommandText = "PRAGMA data_version;";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }
}
