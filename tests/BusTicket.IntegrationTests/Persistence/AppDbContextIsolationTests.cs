using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.IntegrationTests.Persistence;

/// <summary>
/// The safety net on the real model: even a query that forgets the company condition only sees the
/// caller's own bus types and buses. Services do not rely on this; they filter explicitly as well.
/// </summary>
public sealed class AppDbContextIsolationTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Company_owned_sets_are_filtered_by_the_callers_company()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var (companyA, companyB) = await SeedTwoCompaniesAsync(scope);

        await using var asAdminA = CreateContext(scope, new StubCurrentUser(Roles.CompanyAdmin, companyA));
        await using var asPassenger = CreateContext(scope, new StubCurrentUser(Roles.Passenger, CompanyId: null));
        await using var asSystem = CreateContext(scope, new StubCurrentUser(Role: null, CompanyId: null));

        // No Where clause on purpose: this is the "forgotten check" the filter must catch.
        Assert.All(await asAdminA.BusTypes.ToListAsync(Ct), b => Assert.Equal(companyA, b.CompanyId));
        Assert.All(await asAdminA.Buses.ToListAsync(Ct), b => Assert.Equal(companyA, b.CompanyId));
        Assert.NotEmpty(await asAdminA.Buses.ToListAsync(Ct));

        Assert.Empty(await asPassenger.BusTypes.ToListAsync(Ct));
        Assert.Empty(await asSystem.Buses.ToListAsync(Ct));

        var everything = await asSystem.Buses.IgnoreQueryFilters([QueryFilters.CompanyIsolation]).ToListAsync(Ct);
        Assert.Contains(everything, b => b.CompanyId == companyA);
        Assert.Contains(everything, b => b.CompanyId == companyB);
    }

    [Fact]
    public async Task A_company_id_without_the_company_admin_role_opens_nothing()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var (companyA, _) = await SeedTwoCompaniesAsync(scope);

        await using var db = CreateContext(scope, new StubCurrentUser(Roles.Passenger, companyA));

        Assert.Empty(await db.BusTypes.ToListAsync(Ct));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The options belong to the scope, which must outlive the context.</summary>
    private static AppDbContext CreateContext(AsyncServiceScope scope, ICurrentUser currentUser) =>
        new(scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>(), currentUser);

    private static async Task<(Guid CompanyA, Guid CompanyB)> SeedTwoCompaniesAsync(AsyncServiceScope scope)
    {
        await using var db = CreateContext(scope, new StubCurrentUser(Role: null, CompanyId: null));
        var companyA = Company.Create($"Firma A {Guid.NewGuid():N}");
        var companyB = Company.Create($"Firma B {Guid.NewGuid():N}");
        var typeA = BusType.Create(companyA.Id, "2+1", [new SeatDefinition(1, 1, 1, null)]);
        var typeB = BusType.Create(companyB.Id, "2+1", [new SeatDefinition(1, 1, 1, null)]);
        db.AddRange(companyA, companyB, typeA, typeB,
            Bus.Create(companyA.Id, FleetTestHelpers.NewPlate(), typeA),
            Bus.Create(companyB.Id, FleetTestHelpers.NewPlate(), typeB));
        await db.SaveChangesAsync(Ct);
        return (companyA.Id, companyB.Id);
    }

    private sealed record StubCurrentUser(string? Role, Guid? CompanyId) : ICurrentUser
    {
        public bool IsAuthenticated => Role is not null;

        public Guid? UserId => null;

        public string? IpAddress => null;
    }
}
