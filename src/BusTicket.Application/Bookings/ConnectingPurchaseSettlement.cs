using System.Text.Json;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using BusTicket.Application.Trips;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Bookings;

internal sealed record SettlementFailure(string Code, int? LegIndex = null, int[]? SeatNumbers = null);

public sealed class ConnectingPurchaseSettlement(IApplicationDbContext db, IClock clock, IPnrGenerator pnrs,
    IOptions<ConnectingTripSearchOptions> transfer)
{
    public async Task<ConnectingPurchaseState> SettleAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var purchase = await db.ConnectingPurchases.SingleAsync(p => p.Id == id, ct);
        if (purchase.State != ConnectingPurchaseState.Pending)
            return purchase.State;
        var charge = await db.SimulatedPurchaseOperations.SingleOrDefaultAsync(
            o => o.BusinessKey == id && o.Kind == PurchaseOperationKind.Charge, ct);
        var now = clock.UtcNow;
        if (charge == null && now < purchase.ExpiresUtc)
            return purchase.State;

        var legs = await db.ConnectingPurchaseLegs.Where(l => l.PurchaseId == id).OrderBy(l => l.Position).ToListAsync(ct);
        var ids = legs.Select(l => l.BookingId).ToArray();
        var bookings = await db.Bookings.Where(b => ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
        var passengers = await db.ConnectingPassengers.Where(p => p.PurchaseId == id).ToListAsync(ct);
        var seats = await db.TripSeats.Where(s => s.BookingId.HasValue && ids.Contains(s.BookingId.Value)
            && s.Status == TripSeatStatus.Pending).ToListAsync(ct);

        SettlementFailure? failure = charge is { Succeeded: false } ? new(charge.FailureCode ?? ErrorCodes.PaymentDeclined)
            : now >= purchase.ExpiresUtc ? new(ErrorCodes.BookingExpired) : null;
        if (failure == null)
            failure = await ValidateAsync(purchase, charge!, legs, bookings, passengers, seats, now, ct);

        if (failure == null)
        {
            string? firstPnr = null;
            foreach (var leg in legs)
            {
                var booking = bookings[leg.BookingId];
                var drafts = new List<TicketDraft>();
                foreach (var passenger in passengers)
                {
                    var seat = seats.Single(s => s.BookingId == booking.Id && s.SeatNumber == SeatNumber(leg, passenger));
                    drafts.Add(new(seat.Id, seat.SeatNumber, passenger.FullName, passenger.Gender));
                    seat.MarkSold(booking.Id);
                }
                var pnr = await GeneratePnrAsync(firstPnr, ct);
                booking.Confirm(pnr, drafts, leg.UnitPrice, now);
                firstPnr = pnr;
                var payment = Payment.Succeeded(booking.Id, booking.TotalAmount, charge!.Reference!, now);
                db.Payments.Add(payment);
                leg.Allocate(payment);
            }
            purchase.Transition(ConnectingPurchaseState.Confirmed);
        }
        else
        {
            foreach (var booking in bookings.Values.Where(b => b.Status == BookingStatus.PendingPayment))
                booking.Fail(failure.Code);
            foreach (var seat in seats)
                seat.Release(seat.BookingId!.Value);
            purchase.Transition(charge == null ? ConnectingPurchaseState.Expired :
                charge.Succeeded ? ConnectingPurchaseState.CompensationPending : ConnectingPurchaseState.Declined, failure.Code,
                failure.LegIndex.HasValue ? JsonSerializer.Serialize(failure) : null);
        }
        db.ConnectingPassengers.RemoveRange(passengers);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return purchase.State;
    }

    private async Task<SettlementFailure?> ValidateAsync(ConnectingPurchase purchase, SimulatedPurchaseOperation charge,
        List<ConnectingPurchaseLeg> legs, Dictionary<Guid, Booking> bookings, List<ConnectingPassenger> passengers,
        List<TripSeat> seats, DateTime now, CancellationToken ct)
    {
        if (legs.Count != 2 || passengers.Count is < 1 or > Booking.MaxPassengers || bookings.Count != 2 ||
            bookings.Values.Select(b => b.TripId).Distinct().Count() != 2 || charge.Amount != purchase.Total ||
            charge.PurchaseId != purchase.Id || bookings.Values.Sum(b => b.TotalAmount) != purchase.Total)
            return new("purchase_changed");
        var trips = new List<Trip>();
        foreach (var leg in legs)
        {
            var booking = bookings[leg.BookingId];
            if (booking.UserId != purchase.UserId || booking.Status != BookingStatus.PendingPayment ||
                booking.TotalAmount != passengers.Count * leg.UnitPrice || leg.AllocationPaymentId != null)
                return new("purchase_changed", leg.Position);
            var held = seats.Where(s => s.BookingId == booking.Id).ToList();
            var unavailable = passengers.Where(p => !held.Any(s => s.TripId == booking.TripId &&
                s.SeatNumber == SeatNumber(leg, p) && s.OccupantGender == p.Gender))
                .Select(p => SeatNumber(leg, p)).Order().ToArray();
            if (held.Count != passengers.Count || unavailable.Length != 0)
                return new(ErrorCodes.SeatUnavailable, leg.Position, unavailable);
            try
            {
                var reviewed = new ReviewedLeg(booking.TripId, leg.OriginCityId, leg.DestinationCityId,
                    leg.DepartureUtc, leg.ArrivalUtc, leg.UnitPrice);
                var trip = await ConnectingReservationService.LoadAsync(db, reviewed, leg.Position, now, ct);
                if (leg.CompanyId != trip.CompanyId)
                    return new(ErrorCodes.TripUnavailable, leg.Position);
                trips.Add(trip);
            }
            catch (AppException ex) when (ex.Kind == ErrorKind.Conflict)
            {
                return new(ex.Code, leg.Position);
            }
        }
        return ConnectingTripMatcher.Match([ConnectingReservationService.Candidate(trips[0])],
            [ConnectingReservationService.Candidate(trips[1])], transfer.Value, ct).Count == 0 ? new("invalid_connection") : null;
    }

    private static int SeatNumber(ConnectingPurchaseLeg leg, ConnectingPassenger passenger) =>
        leg.Position == 1 ? passenger.FirstSeat : passenger.SecondSeat;

    private async Task<string> GeneratePnrAsync(string? first, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = pnrs.Generate();
            if (candidate != first && !await db.Bookings.AnyAsync(b => b.Pnr == candidate, ct))
                return candidate;
        }
        throw new InvalidOperationException("Could not generate a unique PNR.");
    }

    public async Task FinishCompensationAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var purchase = await db.ConnectingPurchases.SingleAsync(p => p.Id == id, ct);
        if (purchase.State != ConnectingPurchaseState.CompensationPending)
            return;
        var result = await db.SimulatedPurchaseOperations.SingleOrDefaultAsync(
            o => o.Kind == PurchaseOperationKind.Compensation && o.BusinessKey == id, ct);
        if (result == null)
            return;
        purchase.Transition(result.Succeeded ? ConnectingPurchaseState.Compensated : ConnectingPurchaseState.CompensationFailed,
            result.Succeeded ? purchase.FailureCode : result.FailureCode);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
