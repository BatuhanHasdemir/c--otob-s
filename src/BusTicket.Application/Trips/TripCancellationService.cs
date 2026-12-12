using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

/// <summary>Company admin: cancelling one of the company's trips (PLAN.md §5.4).</summary>
public interface ITripCancellationService
{
    /// <summary>
    /// The trip becomes Cancelled, every active ticket CancelledByCompany with a 100 % refund. Purchases still
    /// paying at that moment are refunded by their own confirmation step (§6.1-f).
    /// </summary>
    Task<TripCancellationDto> CancelAsync(Guid tripId, CancellationToken cancellationToken);
}

public sealed class TripCancellationService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    RefundExecutor refunds,
    ITripService trips) : ITripCancellationService
{
    public async Task<TripCancellationDto> CancelAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var pending = new List<PendingRefund>();

        // BEGIN IMMEDIATE: a passenger cancelling a ticket of this trip at the same moment runs before or after
        // this block, never interleaved, so no ticket is refunded twice (Refunds.TicketId is unique as well).
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            // Another company's trip is reported exactly like a missing one (404).
            var trip = await db.Trips.SingleOrDefaultAsync(t => t.Id == tripId && t.CompanyId == companyId, cancellationToken)
                ?? throw AppException.NotFound("Trip not found.");

            var now = clock.UtcNow;
            if (trip.Status == TripStatus.Cancelled)
            {
                throw AppException.Conflict(ErrorCodes.TripAlreadyCancelled, "The trip is already cancelled.");
            }

            if (trip.DepartureUtc <= now)
            {
                throw AppException.BusinessRule(ErrorCodes.TripDeparted, "A departed trip cannot be cancelled.");
            }

            trip.Cancel(now);

            var tickets = await (
                    from ticket in db.Tickets
                    join booking in db.Bookings on ticket.BookingId equals booking.Id
                    where booking.TripId == trip.Id && ticket.Status == TicketStatus.Active
                    select ticket)
                .ToListAsync(cancellationToken);
            var bookingIds = tickets.Select(t => t.BookingId).Distinct().ToList();
            var payments = await db.Payments
                .Where(p => bookingIds.Contains(p.BookingId) && p.Status == PaymentStatus.Succeeded)
                .ToDictionaryAsync(p => p.BookingId, cancellationToken);

            foreach (var ticket in tickets)
            {
                ticket.CancelByCompany(now);
                var payment = payments[ticket.BookingId];
                var refund = Refund.ForTicket(payment, ticket, 100, RefundReason.TripCancellation, now);
                db.Refunds.Add(refund);
                pending.Add(new PendingRefund(refund, payment.GatewayReference!));
            }

            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }

        await refunds.CompleteAsync(pending);

        return new TripCancellationDto(
            await trips.GetAsync(tripId, CancellationToken.None),
            pending.Count,
            pending.Sum(p => p.Refund.Amount),
            pending.Count(p => p.Refund.Status == RefundStatus.Failed))
        {
            PendingRefundCount = pending.Count(p => p.Refund.Status == RefundStatus.Pending),
            SucceededRefundAmount = pending.Where(p => p.Refund.Status == RefundStatus.Succeeded).Sum(p => p.Refund.Amount),
        };
    }
}
