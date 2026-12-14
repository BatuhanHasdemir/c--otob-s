using BusTicket.Contracts.Trips;

namespace BusTicket.Contracts.Bookings;

/// <summary>
/// Answer of <c>GET /api/tickets/{id}/refund-quote</c>: what cancelling the ticket now would refund,
/// computed by the server's refund policy so the client never re-implements it.
/// </summary>
public sealed record RefundQuoteDto(
    Guid TicketId,
    decimal Price,
    int RatePercent,
    decimal RefundAmount,
    DateTime DepartureUtc,
    DateTime QuotedAtUtc);

/// <summary>
/// Answer of <c>GET /api/refund-policy</c> (public, phase 15): the configured refund schedule, longest notice first.
/// Cancelling with less notice than the last tier refunds nothing.
/// </summary>
public sealed record RefundPolicyDto(IReadOnlyList<RefundTierDto> Tiers);

/// <summary>Cancelling at least <c>HoursBeforeDeparture</c> hours before departure refunds <c>RatePercent</c> of the fare.</summary>
public sealed record RefundTierDto(double HoursBeforeDeparture, int RatePercent);

/// <summary>Answer of <c>POST /api/tickets/{id}/cancel</c>. <c>Refund</c> is null for a 0 % cancellation.</summary>
public sealed record TicketCancellationDto(
    Guid TicketId,
    TicketStatusDto Status,
    DateTime CancelledAtUtc,
    int RatePercent,
    decimal RefundAmount,
    TicketRefundDto? Refund);

/// <summary>Answer of <c>POST /api/company/trips/{id}/cancel</c>: every active ticket refunded in full.</summary>
public sealed record TripCancellationDto(
    CompanyTripDto Trip,
    int CancelledTicketCount,
    decimal RefundedAmount,
    int FailedRefundCount)
{
    public int PendingRefundCount { get; init; }

    // RefundedAmount remains the total instructed. Older responses omit the breakdown.
    public decimal SucceededRefundAmount { get; init; } = RefundedAmount;
}
