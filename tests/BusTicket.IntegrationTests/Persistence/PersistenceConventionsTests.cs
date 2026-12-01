using BusTicket.Infrastructure.Persistence;
using BusTicket.Infrastructure.Persistence.Conventions;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.IntegrationTests.Persistence;

/// <summary>
/// Verifies the model-wide conventions against a real SQLite file: money is stored as INTEGER kuruş
/// (so ORDER BY / SUM work in SQL) and DateTime values come back with Kind=Utc.
/// Uses a small test-only context with the same conventions as AppDbContext.
/// </summary>
public sealed class PersistenceConventionsTests : IDisposable
{
    private readonly TempSqliteDatabase _database = new();

    public PersistenceConventionsTests()
    {
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task Money_is_stored_as_integer_kurus()
    {
        await using (var db = CreateContext())
        {
            db.Samples.Add(new Sample { Amount = 123.45m, OptionalAmount = 0.05m, At = Utc(2026, 12, 1) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = CreateContext())
        {
            var rows = await db.Database
                .SqlQueryRaw<RawMoney>("SELECT typeof(Amount) AS Type, Amount AS Value FROM Samples")
                .ToListAsync(TestContext.Current.CancellationToken);
            var raw = Assert.Single(rows);
            Assert.Equal("integer", raw.Type);
            Assert.Equal(12345L, raw.Value);

            var sample = await db.Samples.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(123.45m, sample.Amount);
            Assert.Equal(0.05m, sample.OptionalAmount);
        }
    }

    [Fact]
    public async Task Money_can_be_ordered_and_summed_in_sql()
    {
        await using (var db = CreateContext())
        {
            db.Samples.AddRange(
                new Sample { Amount = 100.50m, At = Utc(2026, 12, 1) },
                new Sample { Amount = 9.99m, At = Utc(2026, 12, 1) },
                new Sample { Amount = 1000m, At = Utc(2026, 12, 1) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = CreateContext())
        {
            var ordered = await db.Samples.OrderBy(s => s.Amount).Select(s => s.Amount)
                .ToListAsync(TestContext.Current.CancellationToken);
            var total = await db.Samples.SumAsync(s => s.Amount, TestContext.Current.CancellationToken);

            Assert.Equal([9.99m, 100.50m, 1000m], ordered);
            Assert.Equal(1110.49m, total);
        }
    }

    [Fact]
    public async Task DateTimes_are_read_back_as_utc()
    {
        var at = Utc(2026, 12, 24, 21, 30);
        var optionalAt = Utc(2026, 12, 25, 6, 15);
        await using (var db = CreateContext())
        {
            db.Samples.Add(new Sample { Amount = 1m, At = at, OptionalAt = optionalAt });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = CreateContext())
        {
            var sample = await db.Samples.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(DateTimeKind.Utc, sample.At.Kind);
            Assert.Equal(at, sample.At);
            Assert.NotNull(sample.OptionalAt);
            Assert.Equal(DateTimeKind.Utc, sample.OptionalAt.Value.Kind);
            Assert.Equal(optionalAt, sample.OptionalAt.Value);
        }
    }

    /// <summary>
    /// SQLite stores DateTime as text; trip search and conflict checks rely on range filters and
    /// ordering working on that representation (including sub-second values).
    /// </summary>
    [Fact]
    public async Task DateTimes_can_be_range_filtered_and_ordered_in_sql()
    {
        var baseTime = Utc(2026, 12, 24, 21, 0);
        await using (var db = CreateContext())
        {
            db.Samples.AddRange(
                new Sample { Amount = 3m, At = baseTime.AddHours(5) },
                new Sample { Amount = 1m, At = baseTime },
                new Sample { Amount = 2m, At = baseTime.AddMilliseconds(500) },
                new Sample { Amount = 4m, At = baseTime.AddDays(1) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = CreateContext())
        {
            var end = baseTime.AddDays(1);
            var inRange = await db.Samples
                .Where(s => s.At >= baseTime && s.At < end)
                .OrderBy(s => s.At)
                .Select(s => s.Amount)
                .ToListAsync(TestContext.Current.CancellationToken);

            Assert.Equal([1m, 2m, 3m], inRange);
        }
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task Non_utc_datetime_is_rejected(DateTimeKind kind)
    {
        await using var db = CreateContext();
        db.Samples.Add(new Sample { Amount = 1m, At = new DateTime(2026, 12, 1, 10, 0, 0, kind) });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public async Task Fraction_of_a_kurus_is_rejected()
    {
        await using var db = CreateContext();
        db.Samples.Add(new Sample { Amount = 10.005m, At = Utc(2026, 12, 1) });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    public void Dispose() => _database.Dispose();

    private ConventionsTestDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ConventionsTestDbContext>()
            .UseSqlite(_database.ConnectionString)
            .AddInterceptors(SqlitePragmaInterceptor.Instance)
            .Options);

    private static DateTime Utc(int year, int month, int day, int hour = 0, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    private sealed class ConventionsTestDbContext(DbContextOptions<ConventionsTestDbContext> options) : DbContext(options)
    {
        public DbSet<Sample> Samples => Set<Sample>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            PersistenceConventions.Apply(configurationBuilder);
    }

    private sealed class Sample
    {
        public int Id { get; set; }

        public decimal Amount { get; set; }

        public decimal? OptionalAmount { get; set; }

        public DateTime At { get; set; }

        public DateTime? OptionalAt { get; set; }
    }

    private sealed record RawMoney(string Type, long Value);
}
