using BusTicket.Domain.Common;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.IntegrationTests.Persistence;

/// <summary>
/// Proves the company isolation safety net on a real SQLite file. No real company-owned entity exists
/// before phase 2, so a test-only entity and context use the same <see cref="CompanyIsolation"/> code
/// as <see cref="AppDbContext"/>.
/// </summary>
public sealed class CompanyIsolationTests : IDisposable
{
    private static readonly Guid CompanyA = Guid.NewGuid();
    private static readonly Guid CompanyB = Guid.NewGuid();
    private static readonly Guid CompanyBWidgetId = Guid.NewGuid();

    private readonly TempSqliteDatabase _database = new();

    public CompanyIsolationTests()
    {
        using var db = CreateContext(companyId: null);
        db.Database.EnsureCreated();
        db.Widgets.AddRange(
            new Widget { Id = Guid.NewGuid(), CompanyId = CompanyA, Name = "A1" },
            new Widget { Id = Guid.NewGuid(), CompanyId = CompanyA, Name = "A2" },
            new Widget { Id = CompanyBWidgetId, CompanyId = CompanyB, Name = "B1" });
        db.SaveChanges();
    }

    [Fact]
    public async Task Company_admin_sees_only_its_own_company()
    {
        await using var db = CreateContext(CompanyA);

        var widgets = await db.Widgets.ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, widgets.Count);
        Assert.All(widgets, w => Assert.Equal(CompanyA, w.CompanyId));
    }

    [Fact]
    public async Task Another_companys_row_is_invisible_even_by_id()
    {
        await using var db = CreateContext(CompanyA);

        var widget = await db.Widgets.SingleOrDefaultAsync(w => w.Id == CompanyBWidgetId, TestContext.Current.CancellationToken);

        Assert.Null(widget);
    }

    [Fact]
    public async Task Caller_without_a_company_sees_nothing_by_default()
    {
        await using var db = CreateContext(companyId: null);

        Assert.Equal(0, await db.Widgets.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ignoring_the_named_filter_on_purpose_sees_everything()
    {
        await using var db = CreateContext(companyId: null);

        var count = await db.Widgets
            .IgnoreQueryFilters([CompanyIsolation.FilterName])
            .CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, count);
    }

    /// <summary>The EF model is built once and cached; the filter must still use each context's own caller.</summary>
    [Fact]
    public async Task Filter_is_evaluated_per_context_instance()
    {
        await using var dbA = CreateContext(CompanyA);
        await using var dbB = CreateContext(CompanyB);

        Assert.Equal(2, await dbA.Widgets.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await dbB.Widgets.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, await dbA.Widgets.CountAsync(TestContext.Current.CancellationToken));
    }

    public void Dispose() => _database.Dispose();

    private IsolationTestDbContext CreateContext(Guid? companyId) =>
        new(new DbContextOptionsBuilder<IsolationTestDbContext>().UseSqlite(_database.ConnectionString).Options, companyId);

    public sealed class IsolationTestDbContext(DbContextOptions<IsolationTestDbContext> options, Guid? companyId)
        : DbContext(options), ICompanyScopedDbContext
    {
        public Guid? CurrentCompanyId { get; } = companyId;

        public DbSet<Widget> Widgets => Set<Widget>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Widget>();
            CompanyIsolation.ApplyQueryFilters(modelBuilder, this);
        }
    }

    public sealed class Widget : ICompanyOwned
    {
        public Guid Id { get; set; }

        public Guid CompanyId { get; set; }

        public string Name { get; set; } = string.Empty;
    }
}
