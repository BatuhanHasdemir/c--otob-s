namespace BusTicket.Application.Abstractions;

/// <summary>
/// The payment provider (simulated in this project). Called outside any database transaction.
/// A failed call or a timeout counts as a failed payment (PLAN.md §6.1-e).
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Charges the amount. Declines are returned; technical failures throw.</summary>
    Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken);

    Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// <see cref="BookingId"/> doubles as the merchant reference. The payment token is a secret:
/// <see cref="ToString"/> leaves it out so it cannot reach a log by accident.
/// </summary>
public sealed record ChargeRequest(Guid BookingId, decimal Amount, string PaymentToken)
{
    public override string ToString() => $"ChargeRequest {{ BookingId = {BookingId}, Amount = {Amount} }}";
}

public sealed record ChargeResult(bool Succeeded, string? GatewayReference, string? FailureCode)
{
    public static ChargeResult Success(string gatewayReference) => new(true, gatewayReference, null);

    public static ChargeResult Declined(string failureCode) => new(false, null, failureCode);
}

public sealed record RefundRequest(string GatewayReference, decimal Amount);

public sealed record RefundResult(bool Succeeded, string? RefundReference);

/// <summary>The provider could not process the request (as opposed to declining it).</summary>
public sealed class PaymentGatewayException(string message) : Exception(message);
