using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BusTicket.Infrastructure.Persistence;

/// <summary>
/// Prepares the SQLite database at startup: creates the data directory, switches the file to
/// WAL journal mode (readers no longer block the single writer) and applies pending migrations.
/// </summary>
public sealed class DatabaseInitializer(AppDbContext db, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        EnsureDataDirectoryExists();

        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "PRAGMA journal_mode = WAL;";
            var journalMode = (string?)await command.ExecuteScalarAsync(cancellationToken);

            if (!string.Equals(journalMode, "wal", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("SQLite journal mode is {JournalMode}, expected WAL", journalMode);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        await db.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Database is ready");
    }

    private void EnsureDataDirectoryExists()
    {
        var builder = new SqliteConnectionStringBuilder(db.Database.GetConnectionString());
        var directory = Path.GetDirectoryName(builder.DataSource);
        if (!string.IsNullOrEmpty(directory) && Path.IsPathRooted(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
