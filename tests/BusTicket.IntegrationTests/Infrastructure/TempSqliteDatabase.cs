using Microsoft.Data.Sqlite;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>
/// A throw-away SQLite database file in the temp folder. A real file (not in-memory) is used
/// because an in-memory database lives on a single connection and would hide locking and races.
/// </summary>
public sealed class TempSqliteDatabase : IDisposable
{
    public TempSqliteDatabase()
    {
        var directory = Path.Combine(Path.GetTempPath(), "busticket-tests");
        Directory.CreateDirectory(directory);
        FilePath = Path.Combine(directory, $"{Guid.NewGuid():N}.db");
    }

    public string FilePath { get; }

    public string ConnectionString => $"Data Source={FilePath}";

    public void Dispose()
    {
        // Pooled connections keep the file open on Windows; release them before deleting.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try
            {
                File.Delete(FilePath + suffix);
            }
            catch (IOException)
            {
                // Best effort: a leftover temp file must not fail the test run.
            }
        }
    }
}
