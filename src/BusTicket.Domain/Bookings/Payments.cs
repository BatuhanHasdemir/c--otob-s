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
/// Money returned for a payment. Phase 4 only creates compensation refunds (100 %, no ticket) when a
/// successful payment arrives for a booking that can no longer be confirmed; phase 6 adds ticket refunds.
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
