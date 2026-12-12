using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BusTicket.Contracts.Common;

namespace BusTicket.Application.Bookings;

/// <summary>
/// PLAN.md §6.1-g safety net: if the process dies between the claim and the confirmation, the seats
/// would stay Pending. This expires PendingPayment bookings older than the threshold and releases their
/// seats. Each booking is handled in its own transaction; a concurrent change (the purchase confirming
/// at the same moment) makes that one booking fail with a concurrency conflict and it is looked at again
/// in the next round.
/// </summary>
public interface IBookingSweeper
{
    /// <returns>How many bookings were expired.</returns>
    Task<int> SweepOnceAsync(CancellationToken cancellationToken);
}

public sealed class BookingSweeper(
    IApplicationDbContext db,
    IClock clock,
    IOptions<BookingSweeperOptions> options,
    ILogger<BookingSweeper> logger) : IBookingSweeper
{
    public async Task<int> SweepOnceAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.UtcNow - options.Value.PendingTimeout;
        var staleIds = await db.Bookings
            .Where(b => b.Status == BookingStatus.PendingPayment && b.CreatedAtUtc < cutoff
                && !db.ConnectingPurchaseLegs.Any(l => l.BookingId == b.Id))
            .OrderBy(b => b.CreatedAtUtc)
            .Select(b => b.Id)
            .ToListAsync(cancellationToken);

        var expired = 0;
        foreach (var bookingId in staleIds)
        {
            if (await TryExpireAsync(bookingId, cancellationToken))
            {
                expired++;
            }
        }

        return expired;
    }

    private async Task<bool> TryExpireAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var booking = await db.Bookings.SingleAsync(b => b.Id == bookingId, cancellationToken);
            if (booking.Status != BookingStatus.PendingPayment
                || await db.ConnectingPurchaseLegs.AnyAsync(l => l.BookingId == bookingId, cancellationToken))
            {
                return false;
            }

            booking.Fail(ErrorCodes.BookingExpired);
            var seats = await db.TripSeats
                .Where(s => s.BookingId == bookingId && s.Status == TripSeatStatus.Pending)
                .ToListAsync(cancellationToken);
            foreach (var seat in seats)
            {
                seat.Release(bookingId);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Expired pending booking {BookingId} and released {SeatCount} seats", bookingId, seats.Count);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogInformation("Booking {BookingId} changed while expiring; will retry next round", bookingId);
            return false;
        }
    }
}
