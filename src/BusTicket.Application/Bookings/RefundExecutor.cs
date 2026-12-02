using BusTicket.Application.Abstractions;
using BusTicket.Domain.Bookings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Bookings;

/// <summary>A refund already committed as Pending, and the reference of the payment it returns money from.</summary>
public sealed record PendingRefund(Refund Refund, string GatewayReference);

/// <summary>
/// Second half of every refund (PLAN.md §5.3, §6.1-f): the refund row is committed as Pending together with
/// the cancellation, then the gateway is called outside any transaction and the outcome is recorded.
/// The client's cancellation is ignored here: money that was promised must be sent.
/// A failed refund stays Failed on record; retrying it is out of scope (§5.3), the audit log arrives in phase 7.
/// </summary>
public sealed class RefundExecutor(
    IApplicationDbContext db,
    IPaymentGateway paymentGateway,
    IOptions<PaymentOptions> paymentOptions,
    ILogger<RefundExecutor> logger)
{
    /// <param name="refunds">Refunds tracked by the same <see cref="IApplicationDbContext"/>.</param>
    public async Task CompleteAsync(IReadOnlyCollection<PendingRefund> refunds)
    {
        if (refunds.Count == 0)
        {
            return;
        }

        foreach (var (refund, gatewayReference) in refunds)
        {
            using var timeout = new CancellationTokenSource(paymentOptions.Value.Timeout);
            try
            {
                var result = await paymentGateway.RefundAsync(new RefundRequest(gatewayReference, refund.Amount), timeout.Token);
                if (result.Succeeded)
                {
                    refund.MarkSucceeded();
                }
                else
                {
                    logger.LogError("Refund {RefundId} was rejected by the payment gateway", refund.Id);
                    refund.MarkFailed();
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Refund {RefundId} failed", refund.Id);
                refund.MarkFailed();
            }
        }

        await db.SaveChangesAsync(CancellationToken.None);
    }
}
