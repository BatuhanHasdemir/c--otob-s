using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Identity;
using BusTicket.Infrastructure.Persistence;
using BusTicket.Infrastructure.Persistence.Seed;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Persistence;

/// <summary>The demo data loaded at Development startup (PLAN.md Faz 8, docs/demo.md).</summary>
public sealed class DemoSeedTests(DemoSeedApiFactory factory) : IClassFixture<DemoSeedApiFactory>
{
    private const int Ankara = 6;
    private const int Istanbul = 34;

    [Fact]
    public async Task Development_startup_loads_three_companies_with_both_layouts_and_two_weeks_of_trips()
    {
        var companies = await QueryAsync(factory, db => db.Companies.OrderBy(c => c.Name).Select(c => c.Name).ToListAsync(Ct));
        var busTypes = await QueryAsync(factory, db => db.BusTypes.IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .OrderBy(b => b.Name).Select(b => new { b.Name, Seats = b.Seats.Count }).ToListAsync(Ct));
        var busCount = await QueryAsync(factory, db => db.Buses.IgnoreQueryFilters([QueryFilters.CompanyIsolation]).CountAsync(Ct));
        var trips = await LoadTripsAsync();

        Assert.Equal(["Anadolu Ekspres", "Ege Yıldızı Turizm", "Karadeniz Hatları"], companies);
        Assert.Equal(
            [new { Name = "2+1 Konfor", Seats = 39 }, new { Name = "2+1 Suit", Seats = 30 },
             new { Name = "2+2 Ekonomi", Seats = 44 }, new { Name = "2+2 Standart", Seats = 40 }],
            busTypes);
        // Fifteen buses on the main routes and one on each of the 72 regional lines.
        Assert.Equal(15 + 72, busCount);

        // 23 daily main routes and 72 regional lines both ways, for two weeks from tomorrow (Istanbul calendar);
        // four main routes and 13 regional ones discounted.
        Assert.Equal((23 + 2 * 72) * DemoCatalog.Days, trips.Count);
        Assert.Equal((4 + 13) * DemoCatalog.Days, trips.Count(t => t.ListPrice is not null));
        Assert.All(trips.Where(t => t.ListPrice is not null), t => Assert.True(t.ListPrice > t.Price));
        Assert.All(trips, t => Assert.Equal(TripStatus.Scheduled, t.Status));
        Assert.Equal(InDays(1), trips.Min(t => TurkeyTime.ToLocalDate(t.DepartureUtc)));
        Assert.Equal(InDays(DemoCatalog.Days), trips.Max(t => TurkeyTime.ToLocalDate(t.DepartureUtc)));
    }

    [Fact]
    public async Task Every_province_has_trips_from_it_and_to_it()
    {
        var connections = await GetAsync<List<RouteConnectionDto>>(factory.CreateClient(), "/api/trips/connections");

        var provinces = Enumerable.Range(1, 81).ToList();
        Assert.Equal(provinces, connections.Select(c => c.OriginCityId).Order());
        Assert.Equal(provinces, connections.SelectMany(c => c.DestinationCityIds).Distinct().Order());
    }

    [Fact]
    public async Task No_bus_is_scheduled_on_two_trips_at_once()
    {
        var trips = await LoadTripsAsync();

        Assert.All(trips.GroupBy(t => t.BusId), bus =>
        {
            var slots = bus
                .Select(t => new TripSlot(TurkeyTime.ToLocalDate(t.DepartureUtc), t.DepartureUtc, t.ArrivalUtc))
                .ToList();
            Assert.Empty(TripSchedule.FindConflicts(slots, []));
        });
    }

    [Fact]
    public async Task Search_shows_two_companies_and_the_seat_map_shows_the_adjacent_seat_rule()
    {
        var result = await GetAsync<PagedResult<TripSummaryDto>>(
            factory.CreateClient(),
            $"/api/trips?originCityId={Ankara}&destinationCityId={Istanbul}&date={InDays(1):yyyy-MM-dd}&page=1&size=20");

        Assert.Equal(
            [
                ("Anadolu Ekspres", "08:30", 650m, 27, 30),
                ("Karadeniz Hatları", "12:00", 540m, 44, 44),
                ("Anadolu Ekspres", "23:00", 590m, 30, 30),
            ],
            result.Items.Select(t => (t.CompanyName, LocalTime(t.DepartureUtc), t.Price, t.AvailableSeatCount, t.TotalSeatCount)));

        var seatMap = await SeatMapAsync(factory, result.Items[0].TripId);
        var seats = seatMap.Seats.ToDictionary(s => s.SeatNumber);
        Assert.Equal(GenderDto.Female, seats[2].OccupantGender);
        Assert.Equal(GenderDto.Male, seats[6].OccupantGender);
        Assert.Equal(GenderDto.Male, seats[7].OccupantGender);
        Assert.Equal(GenderDto.Female, seats[3].RestrictedToGender);
        Assert.Equal(GenderDto.Male, seats[5].RestrictedToGender);
    }

    [Fact]
    public async Task Every_demo_account_signs_in_with_the_configured_password()
    {
        var companies = await QueryAsync(factory, db => db.Companies.ToDictionaryAsync(c => c.Name, c => c.Id, Ct));
        (string Email, string Role, Guid? CompanyId)[] expected =
        [
            (DemoCatalog.AnadoluAdminEmail, Roles.CompanyAdmin, companies["Anadolu Ekspres"]),
            (DemoCatalog.EgeAdminEmail, Roles.CompanyAdmin, companies["Ege Yıldızı Turizm"]),
            (DemoCatalog.KaradenizAdminEmail, Roles.CompanyAdmin, companies["Karadeniz Hatları"]),
            (DemoCatalog.OccupancyPassengerEmail, Roles.Passenger, null),
            (DemoCatalog.PassengerEmail, Roles.Passenger, null),
        ];

        foreach (var account in expected)
        {
            var auth = await LoginAsync(factory.CreateClient(), account.Email, DemoSeedApiFactory.DemoPassword);
            Assert.Equal((account.Role, account.CompanyId), (auth.User.Role, auth.User.CompanyId));
        }

        var anadolu = await LoginAsync(factory.CreateClient(), DemoCatalog.AnadoluAdminEmail, DemoSeedApiFactory.DemoPassword);
        var ownTrips = await GetAsync<PagedResult<CompanyTripDto>>(
            factory.CreateAuthenticatedClient(anadolu.AccessToken),
            $"/api/company/trips?dateFrom={InDays(1):yyyy-MM-dd}&dateTo={InDays(DemoCatalog.Days):yyyy-MM-dd}&page=1&size=10");
        Assert.Equal((8 + 2 * 32) * DemoCatalog.Days, ownTrips.TotalCount);
    }

    [Fact]
    public async Task Demo_bookings_are_confirmed_and_paid_like_real_purchases()
    {
        var auth = await LoginAsync(factory.CreateClient(), DemoCatalog.PassengerEmail, DemoSeedApiFactory.DemoPassword);
        var bookings = await GetAsync<List<BookingDto>>(factory.CreateAuthenticatedClient(auth.AccessToken), "/api/bookings");

        Assert.Equal(2, bookings.Count);
        Assert.All(bookings, b =>
        {
            Assert.Equal(BookingStatusDto.Confirmed, b.Status);
            Assert.True(BookingReference.IsWellFormed(b.Pnr!));
            Assert.Equal(b.TotalAmount, b.Tickets.Sum(t => t.Price));
            Assert.All(b.Tickets, t => Assert.Equal(TicketStatusDto.Active, t.Status));
        });
        Assert.Equal(
            [("Ege Yıldızı Turizm", 1440m, 2), ("Karadeniz Hatları", 850m, 1)],
            bookings.OrderBy(b => b.Trip.DepartureUtc).Select(b => (b.Trip.CompanyName, b.TotalAmount, b.Tickets.Count)));

        var payments = await QueryAsync(factory, db => db.Payments.Join(
            db.Bookings, p => p.BookingId, b => b.Id, (p, b) => new { p.Status, p.Amount, b.TotalAmount }).ToListAsync(Ct));
        Assert.Equal(3, payments.Count);
        Assert.All(payments, p => Assert.Equal((PaymentStatus.Succeeded, p.TotalAmount), (p.Status, p.Amount)));
    }

    [Fact]
    public async Task Seeded_changes_are_audited_as_made_by_the_system()
    {
        var companyRecords = await QueryAsync(factory, db => db.AuditLogs
            .Where(a => a.EntityName == AuditNames.Company && a.Action == AuditNames.Created)
            .ToListAsync(Ct));

        Assert.Equal(3, companyRecords.Count);
        Assert.All(companyRecords, a =>
        {
            Assert.Null(a.UserId);
            Assert.Null(a.IpAddress);
            Assert.NotNull(a.CompanyId);
        });
    }

    [Fact]
    public async Task Running_the_seeder_again_changes_nothing()
    {
        var before = await CountsAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync(Ct);

        Assert.Equal(DemoSeedOutcome.DatabaseNotEmpty, outcome);
        Assert.Equal(before, await CountsAsync());
    }

    private Task<(int Companies, int Trips, int Users, int Bookings)> CountsAsync() =>
        QueryAsync(factory, async db => (
            await db.Companies.CountAsync(Ct),
            await db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation]).CountAsync(Ct),
            await db.Users.CountAsync(Ct),
            await db.Bookings.CountAsync(Ct)));

    private Task<List<Trip>> LoadTripsAsync() =>
        QueryAsync(factory, db => db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation]).AsNoTracking().ToListAsync(Ct));

    private static string LocalTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TurkeyTime.Zone)
            .ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>When the demo seed must not run, and that a failed seed leaves nothing behind.</summary>
public sealed class DemoSeedGateTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    private const string Password = "demo-seed-gate-password";

    [Fact]
    public async Task The_test_host_does_not_load_demo_data()
    {
        Assert.False(await QueryAsync(factory, db => db.Users.AnyAsync(u => u.Email == DemoCatalog.PassengerEmail, Ct)));
    }

    [Theory]
    [InlineData("Testing", true, Password, DemoSeedOutcome.NotDevelopment)]
    [InlineData("Production", true, Password, DemoSeedOutcome.NotDevelopment)]
    [InlineData("Development", false, Password, DemoSeedOutcome.Disabled)]
    [InlineData("Development", true, null, DemoSeedOutcome.PasswordMissing)]
    [InlineData("Development", true, "  ", DemoSeedOutcome.PasswordMissing)]
    public async Task The_seed_runs_only_in_Development_when_enabled_and_given_a_password(
        string environment, bool enabled, string? password, DemoSeedOutcome expected)
    {
        var companiesBefore = await QueryAsync(factory, db => db.Companies.CountAsync(Ct));

        await using var scope = factory.Services.CreateAsyncScope();
        var outcome = await CreateSeeder(scope, environment, enabled, password).SeedAsync(Ct);

        Assert.Equal(expected, outcome);
        Assert.Equal(companiesBefore, await QueryAsync(factory, db => db.Companies.CountAsync(Ct)));
    }

    [Fact]
    public async Task A_database_with_a_company_is_left_alone()
    {
        await CreateCompanyAsync(factory);
        var tripsBefore = await TripCountAsync(factory);

        await using var scope = factory.Services.CreateAsyncScope();
        var outcome = await CreateSeeder(scope, "Development", enabled: true, Password).SeedAsync(Ct);

        Assert.Equal(DemoSeedOutcome.DatabaseNotEmpty, outcome);
        Assert.Equal(tripsBefore, await TripCountAsync(factory));
    }

    [Fact]
    public async Task A_database_where_a_demo_e_mail_is_taken_is_left_alone()
    {
        await using var fresh = new BusTicketApiFactory();
        await RegisterAsync(fresh.CreateClient(), DemoCatalog.PassengerEmail);

        await using var scope = fresh.Services.CreateAsyncScope();
        var outcome = await CreateSeeder(scope, "Development", enabled: true, Password).SeedAsync(Ct);

        Assert.Equal(DemoSeedOutcome.DatabaseNotEmpty, outcome);
        Assert.Equal(0, await QueryAsync(fresh, db => db.Companies.CountAsync(Ct)));
    }

    [Fact]
    public async Task A_failed_seed_leaves_nothing_behind_and_does_not_reveal_the_password()
    {
        const string tooShort = "short-pw";
        await using var fresh = new BusTicketApiFactory();

        await using var scope = fresh.Services.CreateAsyncScope();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateSeeder(scope, "Development", enabled: true, tooShort).SeedAsync(Ct));

        Assert.Contains("PasswordTooShort", error.Message);
        Assert.DoesNotContain(tooShort, error.Message);
        Assert.Equal(
            (0, 0, 0),
            await QueryAsync(fresh, async db => (
                await db.Companies.CountAsync(Ct),
                await TripsOf(db).CountAsync(Ct),
                await db.AuditLogs.CountAsync(a => a.EntityName == AuditNames.Company, Ct))));
    }

    private static DemoDataSeeder CreateSeeder(AsyncServiceScope scope, string environment, bool enabled, string? password)
    {
        var services = scope.ServiceProvider;
        return new DemoDataSeeder(
            services.GetRequiredService<AppDbContext>(),
            services.GetRequiredService<UserManager<ApplicationUser>>(),
            Options.Create(new DemoSeedOptions { Enabled = enabled, Password = password }),
            new StubHostEnvironment(environment),
            services.GetRequiredService<IClock>(),
            services.GetRequiredService<IPnrGenerator>(),
            NullLogger<DemoDataSeeder>.Instance);
    }

    private static Task<int> TripCountAsync(BusTicketApiFactory factory) =>
        QueryAsync(factory, db => TripsOf(db).CountAsync(Ct));

    private static IQueryable<Trip> TripsOf(AppDbContext db) =>
        db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation]);
}
