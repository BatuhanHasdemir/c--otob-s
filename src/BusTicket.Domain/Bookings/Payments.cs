namespace BusTicket.Domain.Bookings;

/// <summary>The outcome of one charge attempt for a booking. No card data exists anywhere in the system.</summary>
public sealed class Payment
{
    public const int GatewayReferenceMaxLength = 100;
    public const int FailureCodeMaxLength = 50;

    private Payment()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid BookingId { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentStatus Status { get; private set; }

    public string? GatewayReference { get; private set; }

    public string? FailureCode { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static Payment Succeeded(Guid bookingId, decimal amount, string gatewayReference, DateTime nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayReference);
        return Create(bookingId, amount, PaymentStatus.Succeeded, gatewayReference, failureCode: null, nowUtc);
    }

    /// <summary>The gateway answered and refused the charge (e.g. insufficient funds).</summary>
    public static Payment Declined(Guid bookingId, decimal amount, string failureCode, DateTime nowUtc) =>
        Create(bookingId, amount, PaymentStatus.Declined, gatewayReference: null, failureCode, nowUtc);

    /// <summary>The gateway could not be reached, failed or timed out.</summary>
    public static Payment Failed(Guid bookingId, decimal amount, string failureCode, DateTime nowUtc) =>
        Create(bookingId, amount, PaymentStatus.Failed, gatewayReference: null, failureCode, nowUtc);

    private static Payment Create(
        Guid bookingId, decimal amount, PaymentStatus status, string? gatewayReference, string? failureCode, DateTime nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            BookingId = bookingId,
            Amount = amount,
            Status = status,
            GatewayReference = gatewayReference,
            FailureCode = failureCode,
            CreatedAtUtc = nowUtc,
        };
}

/// <summary>
/// Money returned for a payment. A compensation refund (100 %, no ticket) returns a successful payment
/// for a booking that could not be confirmed (phase 4). A ticket refund returns part or all of one
/// ticket's price when the passenger cancels it or the company cancels the trip (phase 6).
/// Lifecycle: Pending (written with the cancellation) → Succeeded | Failed (after the gateway call).
/// </summary>
public sealed class Refund
{
    private Refund()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    /// <summary>Null for a compensation refund; at most one refund per ticket otherwise.</summary>
    public Guid? TicketId { get; private set; }

    public decimal Amount { get; private set; }

    public int RatePercent { get; private set; }

    public RefundReason Reason { get; private set; }

    public RefundStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public static Refund Compensation(Payment payment, DateTime nowUtc)
    {
        if (payment.Status != PaymentStatus.Succeeded)
        {
            throw new InvalidOperationException("Only a successful payment can be refunded.");
        }

        return new Refund
        {
            Id = Guid.CreateVersion7(),
            PaymentId = payment.Id,
            TicketId = null,
            Amount = payment.Amount,
            RatePercent = 100,
            Reason = RefundReason.Compensation,
            Status = RefundStatus.Pending,
            CreatedAtUtc = nowUtc,
        };
    }

    /// <summary>
    /// The refund of a cancelled ticket: <paramref name="ratePercent"/> of the price the passenger paid,
    /// rounded to kuruş. A 0 % cancellation has no refund at all, so the rate must be positive here.
    /// </summary>
    public static Refund ForTicket(Payment payment, Ticket ticket, int ratePercent, RefundReason reason, DateTime nowUtc)
    {
        if (payment.Status != PaymentStatus.Succeeded || payment.BookingId != ticket.BookingId)
        {
            throw new InvalidOperationException("A ticket is refunded from its booking's successful payment.");
        }

        if (reason == RefundReason.Compensation)
        {
            throw new ArgumentException("Compensation refunds are not tied to a ticket.", nameof(reason));
        }

        if (ticket.IsActive)
        {
            throw new InvalidOperationException("Only a cancelled ticket is refunded.");
        }

        if (ratePercent is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(ratePercent), "A ticket refund needs a rate between 1 and 100.");
        }

        return new Refund
        {
            Id = Guid.CreateVersion7(),
            PaymentId = payment.Id,
            TicketId = ticket.Id,
            Amount = RefundPolicy.Amount(ticket.Price, ratePercent),
            RatePercent = ratePercent,
            Reason = reason,
            Status = RefundStatus.Pending,
            CreatedAtUtc = nowUtc,
        };
    }

    public void MarkSucceeded() => Complete(RefundStatus.Succeeded);

    public void MarkFailed() => Complete(RefundStatus.Failed);

    private void Complete(RefundStatus status)
    {
        if (Status != RefundStatus.Pending)
        {
            throw new InvalidOperationException($"Refund is already {Status}.");
        }

        Status = status;
    }
}
