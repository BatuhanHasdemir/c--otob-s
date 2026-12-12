using System.Net;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Application.Bookings;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Bookings;

public sealed class ConnectingReservationTests : IAsyncDisposable
{
    private readonly BusTicketApiFactory factory = new();
    public ValueTask DisposeAsync() => factory.DisposeAsync();

    private sealed record PassengerIdentity(Guid? UserId) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public string Role => Roles.Passenger;
        public Guid? CompanyId => null;
        public string? IpAddress => null;
    }

    private sealed record FixedClock(DateTime UtcNow) : IClock;

    internal sealed record Scenario(ConnectingReservationRequest Body, PassengerSession Owner, PassengerSession Other, Guid SecondCompany);

    private Task<Scenario> SetupAsync(bool sameCompany = false, string secondTime = "11:30", int destination = 35) =>
        SetupAsync(factory, sameCompany, secondTime, destination);

    internal static async Task<Scenario> SetupAsync(BusTicketApiFactory factory, bool sameCompany = false,
        string secondTime = "11:30", int destination = 35)
    {
        var firstAdmin = await CompanyAdminAsync(factory);
        var otherAdmin = await CompanyAdminAsync(factory);
        var secondAdmin = sameCompany ? firstAdmin : otherAdmin;
        var firstFleet = await CreateFleetAsync(firstAdmin.Client, TwoPlusOne(3));
        var secondFleet = await CreateFleetAsync(secondAdmin.Client, TwoPlusTwo(3));
        var day = InDays(10);
        var first = await CreateTripAsync(firstAdmin.Client, TripRequest(firstFleet.Bus.Id, day, durationMinutes: 60, price: 300m));
        var second = await CreateTripAsync(secondAdmin.Client, TripRequest(secondFleet.Bus.Id, day, secondTime,
            origin: 6, destination: destination, durationMinutes: 60, price: 500m));
        return new(new(Leg(first), Leg(second), [new(" Ada  Kaya ", GenderDto.Female, 2, 1)]),
            await PassengerAsync(factory), await PassengerAsync(factory), secondAdmin.CompanyId);
    }

    private static ReviewedLeg Leg(CompanyTripDto t) =>
        new(t.Id, t.OriginCityId, t.DestinationCityId, t.DepartureUtc, t.ArrivalUtc, t.Price);

    private ConnectingReservationService Service(PassengerSession passenger) =>
        ActivatorUtilities.CreateInstance<ConnectingReservationService>(factory.Services, new PassengerIdentity(passenger.Auth.User.Id));

    [Theory]
    [InlineData(true, 1, "11:30")]
    [InlineData(false, 5, "17:00")]
    public async Task Reserves_both_layouts_at_inclusive_transfer_bounds(bool same, int count, string time)
    {
        var s = await SetupAsync(same, time);
        var people = Enumerable.Range(1, count).Select(i => new ConnectingPassengerRequest($"  Yolcu   {i} ", GenderDto.Female,
            i, count - i + 1)).ToArray();
        var body = s.Body with { Passengers = people };
        var service = Service(s.Owner);
        var key = NewKey();
        var result = await service.ReserveAsync(key, body, Ct);
        var replay = await service.ReserveAsync(key, body with { Passengers = people.Reverse().ToArray() }, Ct);
        Assert.Equal(result with { Replayed = true }, replay);
        await QueryAsync(factory, async db =>
        {
            var purchase = await db.ConnectingPurchases.SingleAsync(Ct);
            Assert.Equal(count * 800m, purchase.Total);
            var children = await db.Bookings.ToListAsync(Ct);
            Assert.Equal(2, children.Count);
            Assert.All(children, b => Assert.Equal(s.Owner.Auth.User.Id, b.UserId));
            Assert.Equal(purchase.Total, children.Sum(b => b.TotalAmount));
            var legs = await db.ConnectingPurchaseLegs.OrderBy(l => l.Position).ToListAsync(Ct);
            Assert.Equal(new[] { 300m, 500m }, legs.Select(l => l.UnitPrice));
            Assert.Equal(same, legs[0].CompanyId == legs[1].CompanyId);
            var drafts = await db.ConnectingPassengers.OrderBy(p => p.FirstSeat).ToListAsync(Ct);
            Assert.Equal(people.Select(p => (p.FirstSeat, p.SecondSeat, $"Yolcu {p.FirstSeat}")),
                drafts.Select(p => (p.FirstSeat, p.SecondSeat, p.FullName)));
            Assert.Equal(count * 2, await db.TripSeats.CountAsync(x => x.Status == TripSeatStatus.Pending, Ct));
            Assert.False(await db.Payments.AnyAsync(Ct));
            return true;
        });
        var changed = await Assert.ThrowsAsync<AppException>(() => service.ReserveAsync(key, body with
        {
            Passengers = [people[0] with { FullName = "Changed Name" }],
        }, Ct));
        Assert.Equal(ErrorCodes.IdempotencyKeyReuse, changed.Code);
        var other = await Service(s.Other).ReserveAsync(key, body with
        {
            Passengers = [new("Other Person", GenderDto.Female, 8, 10)],
        }, Ct);
        Assert.NotEqual(result.PurchaseId, other.PurchaseId);
    }

    [Theory]
    [InlineData("city", "invalid_connection")]
    [InlineData("time", "invalid_connection")]
    [InlineData("inactive", ErrorCodes.TripUnavailable)]
    [InlineData("price", "trip_changed")]
    [InlineData("schedule", "trip_changed")]
    [InlineData("missing", ErrorCodes.SeatNotFound)]
    [InlineData("taken", ErrorCodes.SeatUnavailable)]
    [InlineData("neighbour", ErrorCodes.GenderRuleViolation)]
    [InlineData("duplicate", ErrorCodes.ValidationFailed)]
    [InlineData("write", "injected")]
    public async Task Rejection_preserves_all_seats_versions_and_reservation_tables(string fault, string code)
    {
        var s = await SetupAsync(secondTime: fault == "time" ? "11:29" : "11:30", destination: fault == "city" ? 34 : 35);
        var body = s.Body;
        var person = body.Passengers[0];
        switch (fault)
        {
            case "inactive":
                await QueryAsync(factory, db => db.Companies.Where(c => c.Id == s.SecondCompany)
                    .ExecuteUpdateAsync(set => set.SetProperty(c => c.IsActive, false), Ct));
                break;
            case "price": body = body with { SecondLeg = body.SecondLeg with { UnitPrice = 501m } }; break;
            case "schedule": body = body with { SecondLeg = body.SecondLeg with { ArrivalUtc = body.SecondLeg.ArrivalUtc.AddMinutes(1) } }; break;
            case "missing": body = body with { Passengers = [person with { SecondSeat = 99 }] }; break;
            case "taken": case "neighbour":
                await MarkSeatTakenAsync(factory, body.SecondLeg.TripId, fault == "taken" ? 1 : 2, Gender.Male);
                break;
            case "duplicate": body = body with { Passengers = [person, person with { FirstSeat = 5 }] }; break;
            case "write":
                await QueryAsync(factory, db => db.Database.ExecuteSqlRawAsync(
                    "CREATE TRIGGER reject_leg BEFORE INSERT ON ConnectingPurchaseLegs WHEN NEW.Position = 2 BEGIN SELECT RAISE(ABORT, 'injected'); END;", Ct));
                break;
        }

        var before = await InventoryAsync();
        var service = Service(s.Owner);
        if (fault == "write")
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => service.ReserveAsync(NewKey(), body, Ct));
            Assert.Contains(code, error.GetBaseException().Message);
        }
        else
        {
            var error = await Assert.ThrowsAsync<AppException>(() => service.ReserveAsync(NewKey(), body, Ct));
            Assert.Equal(code, error.Code);
        }
        Assert.Equal(before, await InventoryAsync());
        Assert.Equal((0, 0, 0, 0), await CountsAsync());
    }

    private Task<(int, int, int, int)> CountsAsync() => QueryAsync(factory, async db =>
        (await db.ConnectingPurchases.CountAsync(Ct), await db.ConnectingPurchaseLegs.CountAsync(Ct),
            await db.Bookings.CountAsync(Ct), await db.ConnectingPassengers.CountAsync(Ct)));

    private async Task<object[]> InventoryAsync() => await QueryAsync(factory, async db =>
        (await db.TripSeats.OrderBy(x => x.Id).Select(x => new { x.Id, x.Version, x.BookingId, x.OccupantGender, x.Status })
            .ToListAsync(Ct)).Cast<object>().ToArray());

    [Theory]
    [InlineData("replay")]
    [InlineData("same-seat")]
    [InlineData("adjacent")]
    [InlineData("direct")]
    public async Task Concurrent_requests_have_one_winner(string race)
    {
        var s = await SetupAsync();
        var key = NewKey();
        using var barrier = new Barrier(2);
        Task<T> Start<T>(Func<Task<T>> action) => Task.Run(async () =>
        {
            Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(20), Ct));
            return await action();
        }, Ct);

        async Task<ReservationResult?> Group(PassengerSession owner, string groupKey, ConnectingReservationRequest body)
        {
            try { return await Service(owner).ReserveAsync(groupKey, body, Ct); }
            catch (AppException e) when (e.Code is ErrorCodes.SeatUnavailable or ErrorCodes.GenderRuleViolation) { return null; }
        }

        var first = Start(() => Group(s.Owner, key, s.Body));
        if (race == "direct")
        {
            var direct = await Start(() => PostBookingAsync(s.Other.Client, Request(s.Body.FirstLeg.TripId, Success, P(2, GenderDto.Male))));
            var group = await first;
            Assert.Equal(group == null ? HttpStatusCode.Created : HttpStatusCode.Conflict, direct.StatusCode);
            Assert.Equal(group == null ? (0, 0, 1, 0) : (1, 2, 2, 1), await CountsAsync());
        }
        else
        {
            var body = race == "adjacent" ? s.Body with { Passengers = [new("Other Person", GenderDto.Male, 3, 7)] } : s.Body;
            var results = await Task.WhenAll(first, Start(() => Group(race == "replay" ? s.Owner : s.Other,
                race == "replay" ? key : NewKey(), body)));
            if (race == "replay")
            {
                Assert.NotNull(results[0]);
                Assert.NotNull(results[1]);
                Assert.Equal(results[0]!.PurchaseId, results[1]!.PurchaseId);
                Assert.NotEqual(results[0]!.Replayed, results[1]!.Replayed);
            }
            else
                Assert.Single(results, r => r != null);
            Assert.Equal((1, 2, 2, 1), await CountsAsync());
        }
        Assert.Equal(1, await QueryAsync(factory, db => db.TripSeats.CountAsync(x =>
            x.TripId == s.Body.FirstLeg.TripId && x.BookingId != null, Ct)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Only_group_expiry_can_release_unpaid_children(bool hasCharge)
    {
        var s = await SetupAsync();
        var service = Service(s.Owner);
        var key = NewKey();
        var reservation = await service.ReserveAsync(key, s.Body, Ct);
        Assert.False(await service.ExpireUnpaidAsync(reservation.PurchaseId, Ct));
        if (hasCharge)
            await QueryAsync(factory, async db =>
            {
                db.SimulatedPurchaseOperations.Add(new() { Kind = PurchaseOperationKind.Charge, PurchaseId = reservation.PurchaseId,
                    BusinessKey = reservation.PurchaseId, Amount = 800m, Reference = "test-charge", Succeeded = true, CreatedUtc = factory.Clock.UtcNow });
                return await db.SaveChangesAsync(Ct);
            });
        factory.Clock.Advance(reservation.ExpiresUtc - factory.Clock.UtcNow + TimeSpan.FromSeconds(1));
        Assert.Equal(0, await SweepAsync(factory));
        Assert.Equal(2, await QueryAsync(factory, db => db.Bookings.CountAsync(b => b.Status == BookingStatus.PendingPayment, Ct)));
        var boundary = ActivatorUtilities.CreateInstance<ConnectingReservationService>(factory.Services,
            new PassengerIdentity(s.Owner.Auth.User.Id), new FixedClock(reservation.ExpiresUtc));
        Assert.Equal(!hasCharge, await boundary.ExpireUnpaidAsync(reservation.PurchaseId, Ct));
        Assert.False(await service.ExpireUnpaidAsync(reservation.PurchaseId, Ct));
        Assert.Equal(hasCharge ? ConnectingPurchaseState.Pending : ConnectingPurchaseState.Expired,
            (await service.ReserveAsync(key, s.Body, Ct)).State);
        Assert.Equal(hasCharge ? 0 : 2, await QueryAsync(factory, db => db.Bookings.CountAsync(b => b.FailureCode == ErrorCodes.BookingExpired, Ct)));
        Assert.Equal(hasCharge ? 2 : 0, await QueryAsync(factory, db => db.TripSeats.CountAsync(x => x.BookingId != null, Ct)));
        Assert.Equal(hasCharge ? 1 : 0, await QueryAsync(factory, db => db.ConnectingPassengers.CountAsync(Ct)));
    }
}
