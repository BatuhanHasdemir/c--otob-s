using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Application.Common;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Tickets;

/// <summary>Passenger use cases for one ticket. Only the ticket's owner sees it; anyone else gets 404.</summary>
public interface ITicketService
{
    /// <summary>What cancelling now would refund (the same calculation <see cref="CancelAsync"/> uses).</summary>
    Task<RefundQuoteDto> QuoteRefundAsync(Guid ticketId, CancellationToken cancellationToken);

    /// <summary>
    /// PLAN.md §5.3: in one transaction the ticket is cancelled, its seat becomes available and a pending refund
    /// is written; then the gateway refunds and the refund is marked succeeded or failed.
    /// </summary>
    Task<TicketCancellationDto> CancelAsync(Guid ticketId, CancellationToken cancellationToken);

    /// <summary>The ticket as a PDF with a QR code; only for an active ticket.</summary>
    Task<TicketPdf> GetPdfAsync(Guid ticketId, CancellationToken cancellationToken);
}

public sealed class TicketService(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    RefundExecutor refunds,
    ITicketPdfGenerator pdfGenerator,
    IOptions<RefundPolicyOptions> refundPolicyOptions) : ITicketService
{
    public async Task<RefundQuoteDto> QuoteRefundAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        var owned = await FindOwnedAsync(ticketId, tracking: false, cancellationToken);
        var now = clock.UtcNow;
        EnsureCancellable(owned.Ticket, owned.Trip, now);

        var rate = Policy.RateFor(owned.Trip.DepartureUtc, now);
        return new RefundQuoteDto(
            owned.Ticket.Id, owned.Ticket.Price, rate, RefundPolicy.Amount(owned.Ticket.Price, rate), owned.Trip.DepartureUtc, now);
    }

    public async Task<TicketCancellationDto> CancelAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        Ticket ticket;
        int rate;
        DateTime now;
        PendingRefund? refund = null;

        // BEGIN IMMEDIATE: the ticket is read under the write lock, so a second cancellation or the company's
        // trip cancellation waits and then sees a cancelled ticket. Refunds.TicketId is unique as a second net.
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var owned = await FindOwnedAsync(ticketId, tracking: true, cancellationToken);
            ticket = owned.Ticket;
            now = clock.UtcNow;
            EnsureCancellable(ticket, owned.Trip, now);

            rate = Policy.RateFor(owned.Trip.DepartureUtc, now);
            ticket.CancelByPassenger(now);
            var seat = await db.TripSeats.SingleAsync(s => s.Id == ticket.TripSeatId, cancellationToken);
            seat.Vacate(ticket.BookingId);

            // A 0 % cancellation frees the seat without a refund (§5.3: "cancelled, no refund").
            if (RefundPolicy.Amount(ticket.Price, rate) > 0)
            {
                var payment = await db.Payments.SingleAsync(
                    p => p.BookingId == ticket.BookingId && p.Status == PaymentStatus.Succeeded, cancellationToken);
                var row = Refund.ForTicket(payment, ticket, rate, RefundReason.PassengerCancellation, now);
                db.Refunds.Add(row);
                refund = new PendingRefund(row, payment.GatewayReference!);
            }

            // Past this point the request's cancellation no longer applies: the change is committed and refunded.
            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        }

        if (refund is not null)
        {
            await refunds.CompleteAsync([refund]);
        }

        return new TicketCancellationDto(
            ticket.Id,
            ticket.Status.ToDto(),
            now,
            rate,
            refund?.Refund.Amount ?? 0m,
            refund?.Refund.ToDto());
    }

    public async Task<TicketPdf> GetPdfAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        var owned = await FindOwnedAsync(ticketId, tracking: false, cancellationToken);
        if (!owned.Ticket.IsActive)
        {
            throw TicketNotActive();
        }

        var trip = owned.Trip;
        var companyName = await db.Companies
            .Where(c => c.Id == trip.CompanyId)
            .Select(c => c.Name)
            .SingleAsync(cancellationToken);
        var cityNames = await db.Cities
            .Where(c => c.Id == trip.OriginCityId || c.Id == trip.DestinationCityId)
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var document = new TicketDocument(
            owned.Pnr,
            owned.Ticket.Id,
            companyName,
            cityNames[trip.OriginCityId],
            cityNames[trip.DestinationCityId],
            owned.Trip.DepartureUtc,
            owned.Trip.ArrivalUtc,
            owned.Ticket.SeatNumber,
            owned.Ticket.PassengerName,
            owned.Ticket.PassengerGender,
            owned.Ticket.Price,
            owned.PurchasedAtUtc);

        return new TicketPdf($"bilet-{owned.Pnr}-koltuk-{owned.Ticket.SeatNumber}.pdf", pdfGenerator.Generate(document));
    }

    private RefundPolicy Policy => refundPolicyOptions.Value.ToPolicy();

    /// <summary>Checks in the order a passenger would understand: already cancelled first, then too late.</summary>
    private static void EnsureCancellable(Ticket ticket, Trip trip, DateTime nowUtc)
    {
        if (!ticket.IsActive)
        {
            throw TicketNotActive();
        }

        if (trip.DepartureUtc <= nowUtc)
        {
            throw AppException.BusinessRule(ErrorCodes.TripDeparted, "A ticket cannot be cancelled after departure.");
        }
    }

    private static AppException TicketNotActive() =>
        AppException.Conflict(ErrorCodes.TicketNotActive, "The ticket is not active (it was already cancelled).");

    /// <summary>The caller's ticket with its booking and trip; another passenger's ticket is reported as missing.</summary>
    private async Task<OwnedTicket> FindOwnedAsync(Guid ticketId, bool tracking, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new AppException(ErrorKind.Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");

        var tickets = tracking ? db.Tickets : db.Tickets.AsNoTracking();
        var found = await (
                from ticket in tickets
                join booking in db.Bookings on ticket.BookingId equals booking.Id
                where ticket.Id == ticketId && booking.UserId == userId && booking.Status == BookingStatus.Confirmed
                select new { Ticket = ticket, booking.TripId, booking.Pnr, booking.ConfirmedAtUtc })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound("Ticket not found.");

        // A passenger's tickets span companies: the isolation filter is bypassed on purpose.
        var trip = await db.Trips
            .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .AsNoTracking()
            .SingleAsync(t => t.Id == found.TripId, cancellationToken);

        return new OwnedTicket(found.Ticket, trip, found.Pnr!, found.ConfirmedAtUtc!.Value);
    }

    private sealed record OwnedTicket(Ticket Ticket, Trip Trip, string Pnr, DateTime PurchasedAtUtc);
}
