using System.Security.Cryptography;
using System.Text.Json;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Application.Common;
using BusTicket.Application.Common.Errors;
using BusTicket.Application.Trips;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Bookings;

public sealed record ReservationResult(Guid PurchaseId, ConnectingPurchaseState State, DateTime ExpiresUtc, bool Replayed);

public sealed class ConnectingReservationService(IServiceScopeFactory scopes, ICurrentUser user, IClock clock,
    IOptions<BookingSweeperOptions> sweeper, IOptions<ConnectingTripSearchOptions> transfer)
{
    public async Task<ReservationResult> ReserveAsync(string key, ConnectingReservationRequest request, CancellationToken ct)
    {
        var owner = user.UserId ?? throw new AppException(ErrorKind.Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");
        if (user.Role != Roles.Passenger)
            throw AppException.Forbidden();
        if (key is null || key.Length is < ContractLimits.IdempotencyKeyMinLength or > ContractLimits.IdempotencyKeyMaxLength
            || key.Any(c => c is < '!' or > '~'))
            throw AppException.Validation("Invalid idempotency key.");

        var normalized = Normalize(request);
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(normalized)));
        try
        {
            return await WithContextAsync(async db =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var existing = await FindAsync(db, owner, key, ct);
                if (existing != null)
                    return Replay(existing, hash);

                var now = clock.UtcNow;
                var first = await LoadAsync(db, normalized.FirstLeg, 1, now, ct);
                var second = await LoadAsync(db, normalized.SecondLeg, 2, now, ct);
                if (ConnectingTripMatcher.Match([Candidate(first)], [Candidate(second)], transfer.Value, ct).Count == 0)
                    throw AppException.BusinessRule("invalid_connection", "Trips do not form an eligible connection.");

                var passengers = normalized.Passengers;
                var purchase = new ConnectingPurchase
                {
                    UserId = owner, Key = key, RequestHash = hash, CreatedUtc = now,
                    ExpiresUtc = now + sweeper.Value.PendingTimeout, Total = (first.Price + second.Price) * passengers.Count,
                };
                db.ConnectingPurchases.Add(purchase);
                await ClaimLegAsync(db, purchase, first, 1, passengers, ct);
                await ClaimLegAsync(db, purchase, second, 2, passengers, ct);
                db.ConnectingPassengers.AddRange(passengers.Select((p, index) =>
                    new ConnectingPassenger(purchase.Id, index + 1, p.FullName, p.Gender.ToDomain(), p.FirstSeat, p.SecondSeat)));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return new ReservationResult(purchase.Id, purchase.State, purchase.ExpiresUtc, false);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            var existing = await WithContextAsync(db => FindAsync(db, owner, key, ct));
            if (existing != null)
                return Replay(existing, hash);
            throw AppException.Conflict(ErrorCodes.SeatUnavailable, "The seat selection has changed.");
        }
    }

    public Task<bool> ExpireUnpaidAsync(Guid purchaseId, CancellationToken ct) => WithContextAsync(async db =>
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var purchase = await db.ConnectingPurchases.SingleOrDefaultAsync(p => p.Id == purchaseId, ct);
        if (purchase == null || purchase.State != ConnectingPurchaseState.Pending || clock.UtcNow < purchase.ExpiresUtc
            || await db.SimulatedPurchaseOperations.AnyAsync(o => o.PurchaseId == purchaseId && o.Kind == PurchaseOperationKind.Charge, ct))
            return false;

        var ids = db.ConnectingPurchaseLegs.Where(l => l.PurchaseId == purchaseId).Select(l => l.BookingId);
        var bookings = await db.Bookings.Where(b => ids.Contains(b.Id)).ToListAsync(ct);
        if (bookings.Count != 2)
            throw new InvalidOperationException("A connecting purchase requires two bookings.");
        foreach (var booking in bookings)
            booking.Fail(ErrorCodes.BookingExpired);

        var seats = await db.TripSeats.Where(s => s.BookingId.HasValue && ids.Contains(s.BookingId.Value)
            && s.Status == TripSeatStatus.Pending).ToListAsync(ct);
        foreach (var seat in seats)
            seat.Release(seat.BookingId!.Value);
        db.ConnectingPassengers.RemoveRange(await db.ConnectingPassengers.Where(p => p.PurchaseId == purchaseId).ToListAsync(ct));
        purchase.Expire(ErrorCodes.BookingExpired);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    });

    private async Task<T> WithContextAsync<T>(Func<IApplicationDbContext, Task<T>> action)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        try
        {
            return await action(db);
        }
        catch (Exception ex) when (db.IsWriteLockTimeout(ex))
        {
            throw new AppException(ErrorKind.ServiceUnavailable, "reservation_busy", "Retry with the same idempotency key.");
        }
    }

    private static Task<ConnectingPurchase?> FindAsync(IApplicationDbContext db, Guid owner, string key, CancellationToken ct) =>
        db.ConnectingPurchases.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == owner && p.Key == key, ct);

    private static ReservationResult Replay(ConnectingPurchase existing, string hash) =>
        existing.RequestHash == hash ? new(existing.Id, existing.State, existing.ExpiresUtc, true)
            : throw AppException.BusinessRule(ErrorCodes.IdempotencyKeyReuse, "This key belongs to a different request.",
                new Dictionary<string, object?> { ["purchaseId"] = existing.Id });

    private static ConnectingReservationRequest Normalize(ConnectingReservationRequest request)
    {
        if (request?.Passengers is not { Count: >= 1 and <= Booking.MaxPassengers } passengers)
            throw AppException.Validation("A reservation requires one to five passengers.");
        if (passengers.Any(p => p == null || string.IsNullOrWhiteSpace(p.FullName) ||
            TextNormalizer.CleanName(p.FullName).Length is < Booking.PassengerNameMinLength or > Booking.PassengerNameMaxLength))
            throw AppException.Validation("Invalid passenger name.");
        var first = NormalizeLeg(request.FirstLeg);
        var second = NormalizeLeg(request.SecondLeg);
        if (passengers.Any(p => p == null || !Enum.IsDefined(p.Gender) || p.FirstSeat is < 1 or > 99 || p.SecondSeat is < 1 or > 99)
            || passengers.DistinctBy(p => p.FirstSeat).Count() != passengers.Count
            || passengers.DistinctBy(p => p.SecondSeat).Count() != passengers.Count)
            throw AppException.Validation("Invalid passenger or repeated seat.");
        return new(first, second, passengers.OrderBy(p => p.FirstSeat).Select(p => p with
        {
            FullName = TextNormalizer.RequireName(p.FullName, Booking.PassengerNameMinLength, Booking.PassengerNameMaxLength, "invalid_passenger_name"),
        }).ToArray());
    }

    private static ReviewedLeg NormalizeLeg(ReviewedLeg leg)
    {
        if (leg == null || leg.TripId == Guid.Empty || leg.UnitPrice <= 0 || decimal.Round(leg.UnitPrice, 2) != leg.UnitPrice
            || leg.OriginCityId is < 1 or > 81 || leg.DestinationCityId is < 1 or > 81 || leg.DepartureUtc.Kind != DateTimeKind.Utc
            || leg.ArrivalUtc.Kind != DateTimeKind.Utc || leg.DepartureUtc >= leg.ArrivalUtc)
            throw AppException.Validation("Invalid reviewed trip.");
        // Use the same decimal scale for equivalent prices in the canonical JSON.
        return leg with { UnitPrice = decimal.Parse(leg.UnitPrice.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.CultureInfo.InvariantCulture) };
    }

    internal static async Task<Trip> LoadAsync(IApplicationDbContext db, ReviewedLeg leg, int position, DateTime now, CancellationToken ct)
    {
        var trip = await db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation]).AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == leg.TripId && db.Companies.Any(c => c.Id == t.CompanyId && c.IsActive), ct);
        var detail = new Dictionary<string, object?> { ["legIndex"] = position };
        if (trip == null || !trip.IsBookable(now))
            throw AppException.Conflict(ErrorCodes.TripUnavailable, "The trip is unavailable.", detail);
        if (leg.UnitPrice != trip.Price || leg.DepartureUtc != trip.DepartureUtc || leg.ArrivalUtc != trip.ArrivalUtc
            || leg.OriginCityId != trip.OriginCityId || leg.DestinationCityId != trip.DestinationCityId)
            throw AppException.Conflict("trip_changed", "Review the updated trip.", detail);
        return trip;
    }

    internal static ConnectingTripLegDto Candidate(Trip t) =>
        new(t.Id, "", t.OriginCityId, "", t.DestinationCityId, "", t.DepartureUtc, t.ArrivalUtc, t.Price, 0);

    private static async Task ClaimLegAsync(IApplicationDbContext db, ConnectingPurchase purchase, Trip trip,
        int position, IReadOnlyList<ConnectingPassengerRequest> passengers, CancellationToken ct)
    {
        var seats = await db.TripSeats.Where(s => s.TripId == trip.Id).ToListAsync(ct);
        var selection = passengers.Select(p => new SeatRequest(position == 1 ? p.FirstSeat : p.SecondSeat, p.Gender.ToDomain())).ToArray();
        try
        {
            BookingService.EnsureSelectionAllowed(seats, selection);
        }
        catch (AppException e)
        {
            throw new AppException(e.Kind, e.Code, e.Message, new Dictionary<string, object?>(e.Extensions) { ["legIndex"] = position });
        }

        var booking = Booking.Start(purchase.UserId, trip.Id, $"§{purchase.Id:N}/{position}", purchase.RequestHash,
            trip.Price * passengers.Count, purchase.CreatedUtc);
        db.Bookings.Add(booking);
        SeatClaims.Claim(booking.Id, seats, selection);
        db.ConnectingPurchaseLegs.Add(new ConnectingPurchaseLeg
        {
            PurchaseId = purchase.Id, Position = position, BookingId = booking.Id, CompanyId = trip.CompanyId,
            UnitPrice = trip.Price, OriginCityId = trip.OriginCityId, DestinationCityId = trip.DestinationCityId,
            DepartureUtc = trip.DepartureUtc, ArrivalUtc = trip.ArrivalUtc,
        });
    }
}
