using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BusTicket.Infrastructure.Persistence;

/// <summary>
/// Applies per-connection SQLite settings every time EF Core opens a connection.
/// <c>busy_timeout</c> makes a writer wait for the lock instead of failing immediately with
/// SQLITE_BUSY ("database is locked"); SQLite allows only one writer at a time.
/// (WAL journal mode is persistent in the database file and is set once at startup by
/// <see cref="DatabaseInitializer"/>.)
/// </summary>
public sealed class SqlitePragmaInterceptor : DbConnectionInterceptor
{
    public const int BusyTimeoutMilliseconds = 5000;

    private static readonly string PragmaSql = $"PRAGMA busy_timeout = {BusyTimeoutMilliseconds};";

    public static SqlitePragmaInterceptor Instance { get; } = new();

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = connection.CreateCommand();
        command.CommandText = PragmaSql;
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = PragmaSql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
