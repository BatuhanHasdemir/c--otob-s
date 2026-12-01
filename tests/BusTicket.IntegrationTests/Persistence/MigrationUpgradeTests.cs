using BusTicket.Application.Abstractions;
using BusTicket.Domain.Auth;
using BusTicket.Infrastructure.Identity;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusTicket.IntegrationTests.Persistence;

/// <summary>
/// Phase 2 adds a foreign key to AspNetUsers, which SQLite can only do by rebuilding the table.
/// A database created by phase 1 must keep its users and refresh tokens through that rebuild.
/// </summary>
public sealed class MigrationUpgradeTests : IDisposable
{
    private const string Phase1Migration = "20261201180104_AddIdentityAndRefreshTokens";

    private readonly TempSqliteDatabase _database = new();

    [Fact]
    public async Task Upgrading_a_phase_1_database_keeps_users_and_tokens()
    {
        var ct = TestContext.Current.CancellationToken;
        var userId = Guid.CreateVersion7();

        await using (var db = CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(Phase1Migration, ct);
            db.Users.Add(new ApplicationUser
            {
                Id = userId,
                UserName = "existing@busticket.test",
                NormalizedUserName = "EXISTING@BUSTICKET.TEST",
                Email = "existing@busticket.test",
                NormalizedEmail = "EXISTING@BUSTICKET.TEST",
                FullName = "Mevcut Kullanıcı",
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                SecurityStamp = Guid.NewGuid().ToString(),
            });
            db.RefreshTokens.Add(RefreshToken.Issue(userId, "HASH", Guid.NewGuid(), DateTime.UtcNow, TimeSpan.FromDays(1), null));
            await db.SaveChangesAsync(ct);
        }

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync(ct);

            Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));
            var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
            Assert.Equal("Mevcut Kullanıcı", user.FullName);
            Assert.Null(user.CompanyId);
            Assert.True(await db.RefreshTokens.AnyAsync(t => t.UserId == userId, ct));
        }
    }

    public void Dispose() => _database.Dispose();

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_database.ConnectionString).Options, new SystemUser());

    private sealed class SystemUser : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public Guid? UserId => null;

        public string? Role => null;

        public Guid? CompanyId => null;

        public string? IpAddress => null;
    }
}
