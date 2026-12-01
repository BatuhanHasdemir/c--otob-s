using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.IntegrationTests.Persistence;

/// <summary>Verifies the SQLite settings the concurrency design relies on (PLAN.md §6.1-c).</summary>
public sealed class SqliteSetupTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Database_uses_wal_journal_mode()
    {
        var result = await QueryPragmaAsync("PRAGMA journal_mode;");

        Assert.Equal("wal", Convert.ToString(result), ignoreCase: true);
    }

    [Fact]
    public async Task Connections_opened_by_ef_core_have_busy_timeout()
    {
        var result = await QueryPragmaAsync("PRAGMA busy_timeout;");

        Assert.Equal(SqlitePragmaInterceptor.BusyTimeoutMilliseconds, Convert.ToInt32(result));
    }

    [Fact]
    public async Task Initial_migration_is_applied()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var pending = await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken);
        var applied = await db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(pending);
        Assert.NotEmpty(applied);
    }

    private async Task<object?> QueryPragmaAsync(string sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = sql;
            return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
