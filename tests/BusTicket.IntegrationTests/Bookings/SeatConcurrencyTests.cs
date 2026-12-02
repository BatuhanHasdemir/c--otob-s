using System.Net;
using BusTicket.Application.Auth;
using BusTicket.Application.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;

namespace BusTicket.IntegrationTests.Bookings;

/// <summary>
/// PLAN.md §6.1 / §11: double sale and adjacent-seat write skew. The deterministic tests run the real
/// claim code (<see cref="SeatClaims"/>) in two separate DbContexts; the parallel tests hammer the API.
/// </summary>
public sealed class SeatConcurrencyTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Twenty_parallel_purchases_of_one_seat_sell_it_exactly_once_and_never_500()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passengers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => PassengerAsync(factory)));

        var responses = await Task.WhenAll(passengers.Select((p, i) => PostBookingAsync(
            p.Client, Request(trip.TripId, Success, P(1, i % 2 == 0 ? GenderDto.Male : GenderDto.Female)))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));

        var (activeTickets, confirmedBookings, seat) = await QueryAsync(factory, async db => (
            await db.Tickets.CountAsync(t => t.Status == TicketStatus.Active
                && db.TripSeats.Any(s => s.Id == t.TripSeatId && s.TripId == trip.TripId && s.SeatNumber == 1), Ct),
            await db.Bookings.CountAsync(b => b.TripId == trip.TripId && b.Status == BookingStatus.Confirmed, Ct),
            await db.TripSeats.SingleAsync(s => s.TripId == trip.TripId && s.SeatNumber == 1, Ct)));
        Assert.Equal((1, 1, TripSeatStatus.Sold), (activeTickets, confirmedBookings, seat.Status));
    }

    /// <summary>§11 "Çift satış — deterministik kanıt".</summary>
    [Fact]
    public async Task Double_sale_two_contexts_claiming_the_same_seat_only_the_first_save_succeeds()
    {
        var trip = await CreateBookableTripAsync(factory);
        await using var scopeA = factory.Services.CreateAsyncScope();
        await using var scopeB = factory.Services.CreateAsyncScope();
        var (dbA, seatsA, bookingA) = await StartClaimAsync(scopeA, trip.TripId);
        var (dbB, seatsB, bookingB) = await StartClaimAsync(scopeB, trip.TripId);

        SeatClaims.Claim(bookingA.Id, seatsA, [new SeatRequest(1, Gender.Male)]);
        SeatClaims.Claim(bookingB.Id, seatsB, [new SeatRequest(1, Gender.Female)]);

        await dbA.SaveChangesAsync(Ct);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync(Ct));
    }

    /// <summary>
    /// §11 "Write skew — deterministik kanıt": seats 2 and 3 are neighbours. Each context sees both empty,
    /// so each passes the gender rule on its own; only the neighbour Touch() makes the second save fail.
    /// </summary>
    [Fact]
    public async Task Write_skew_adjacent_seats_with_different_genders_only_the_first_save_succeeds()
    {
        var trip = await CreateBookableTripAsync(factory);
        await using var scopeA = factory.Services.CreateAsyncScope();
        await using var scopeB = factory.Services.CreateAsyncScope();
        var (dbA, seatsA, bookingA) = await StartClaimAsync(scopeA, trip.TripId);
        var (dbB, seatsB, bookingB) = await StartClaimAsync(scopeB, trip.TripId);
        SeatRequest[] requestA = [new(2, Gender.Male)];
        SeatRequest[] requestB = [new(3, Gender.Female)];

        Assert.True(SeatSelectionPolicy.Evaluate(Snapshots(seatsA), requestA).IsAllowed);
        Assert.True(SeatSelectionPolicy.Evaluate(Snapshots(seatsB), requestB).IsAllowed);
        SeatClaims.Claim(bookingA.Id, seatsA, requestA);
        SeatClaims.Claim(bookingB.Id, seatsB, requestB);

        await dbA.SaveChangesAsync(Ct);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync(Ct));
    }

    /// <summary>§6.1-d / §11 "Çoklu koltuk atomikliği": one conflicting seat rolls back the whole claim.</summary>
    [Fact]
    public async Task Multi_seat_claim_is_all_or_nothing()
    {
        var trip = await CreateBookableTripAsync(factory);
        await using var scopeA = factory.Services.CreateAsyncScope();
        await using var scopeB = factory.Services.CreateAsyncScope();
        var (dbA, seatsA, bookingA) = await StartClaimAsync(scopeA, trip.TripId);
        var (dbB, seatsB, bookingB) = await StartClaimAsync(scopeB, trip.TripId);

        SeatClaims.Claim(bookingA.Id, seatsA, [new SeatRequest(5, Gender.Female)]);
        SeatClaims.Claim(bookingB.Id, seatsB, [new(1, Gender.Female), new(4, Gender.Female), new(5, Gender.Female)]);
        await dbA.SaveChangesAsync(Ct);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync(Ct));

        var (seats, bookingBExists) = await QueryAsync(factory, async db => (
            await db.TripSeats.Where(s => s.TripId == trip.TripId && (s.SeatNumber == 1 || s.SeatNumber == 4)).ToListAsync(Ct),
            await db.Bookings.AnyAsync(b => b.Id == bookingB.Id, Ct)));
        Assert.All(seats, s => Assert.Equal((TripSeatStatus.Available, 0), (s.Status, s.Version)));
        Assert.False(bookingBExists);
    }

    /// <summary>
    /// The database's own guard (decided in phase 4): even code that bypassed the seat rules could not
    /// store a second active ticket for a seat.
    /// </summary>
    [Fact]
    public async Task Database_refuses_a_second_active_ticket_for_the_same_seat()
    {
        var trip = await CreateBookableTripAsync(factory);
        var sold = await BuyAsync((await PassengerAsync(factory)).Client, Request(trip.TripId, Success, P(1, GenderDto.Male)));
        await using var scope = factory.Services.CreateAsyncScope();
        var (db, seats, rogue) = await StartClaimAsync(scope, trip.TripId);
        var soldSeat = seats.Single(s => s.SeatNumber == 1);

        // Confirm a second booking with a ticket pointing at the already sold seat, skipping every rule.
        rogue.Confirm("ZZZZZ2", [new TicketDraft(soldSeat.Id, 1, "Kaçak Yolcu", Gender.Male)], 500m, DateTime.UtcNow);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Contains("UNIQUE", exception.InnerException?.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await QueryAsync(factory, d => d.Tickets.CountAsync(t => t.TripSeatId == soldSeat.Id && t.Status == TicketStatus.Active, Ct)));
        Assert.NotNull(sold.Pnr);
    }

    /// <summary>The stress version of the write skew test; SQLite may serialize it anyway, so it is not the proof.</summary>
    [Fact]
    public async Task Parallel_purchases_of_adjacent_seats_never_seat_different_genders_side_by_side()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passengers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => PassengerAsync(factory)));

        var responses = await Task.WhenAll(passengers.Select((p, i) => PostBookingAsync(p.Client, i % 2 == 0
            ? Request(trip.TripId, Success, P(2, GenderDto.Male))
            : Request(trip.TripId, Success, P(3, GenderDto.Female)))));

        Assert.DoesNotContain(responses, r => (int)r.StatusCode >= 500);
        var pair = await QueryAsync(factory, db => db.TripSeats
            .Where(s => s.TripId == trip.TripId && (s.SeatNumber == 2 || s.SeatNumber == 3) && s.Status == TripSeatStatus.Sold)
            .ToListAsync(Ct));
        Assert.True(pair.Select(s => s.OccupantGender).Distinct().Count() <= 1, "Neighbours of different genders were both sold.");
    }

    private static async Task<(AppDbContext Db, List<TripSeat> Seats, Booking Booking)> StartClaimAsync(
        AsyncServiceScope scope, Guid tripId)
    {
        var factoryUser = await CreatePassengerInScopeAsync(scope);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var seats = await db.TripSeats.Where(s => s.TripId == tripId).ToListAsync(Ct);
        var booking = Booking.Start(factoryUser, tripId, NewKey(), "TEST-HASH", 500m, DateTime.UtcNow);
        db.Bookings.Add(booking);
        return (db, seats, booking);
    }

    private static async Task<Guid> CreatePassengerInScopeAsync(AsyncServiceScope scope)
    {
        var userManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<BusTicket.Infrastructure.Identity.ApplicationUser>>();
        var email = NewEmail("claim");
        var user = new BusTicket.Infrastructure.Identity.ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            FullName = "Claim Test",
            CreatedAtUtc = DateTime.UtcNow,
        };
        Assert.True((await userManager.CreateAsync(user, DefaultPassword)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, Roles.Passenger)).Succeeded);
        return user.Id;
    }

    private static List<SeatSnapshot> Snapshots(IEnumerable<TripSeat> seats) =>
        seats.Select(s => new SeatSnapshot(s.SeatNumber, s.AdjacentSeatNumber, s.IsTaken, s.OccupantGender)).ToList();
}
