using BusTicket.Application.Abstractions;
using BusTicket.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Bookings;

/// <summary>A refund already committed as Pending, and the reference of the payment it returns money from.</summary>
public sealed record PendingRefund(Refund Refund, string GatewayReference);

/// <summary>
/// Second half of every refund (PLAN.md §5.3, §6.1-f): the refund row is committed as Pending together with
/// the cancellation, then the gateway is called outside any transaction and the outcome is recorded.
/// The client's cancellation is ignored here: money that was promised must be sent.
/// Only connecting allocations have a durable simulator ledger for recovery.
/// </summary>
public sealed class RefundExecutor(
    IApplicationDbContext db,
    IPaymentGateway paymentGateway,
    IOptions<PaymentOptions> paymentOptions,
    IServiceScopeFactory scopes,
    ILogger<RefundExecutor> logger)
{
    /// <param name="refunds">Refunds tracked by the same <see cref="IApplicationDbContext"/>.</param>
    public async Task CompleteAsync(IReadOnlyCollection<PendingRefund> refunds)
    {
        if (refunds.Count == 0)
        {
            return;
        }

        var paymentIds = refunds.Select(r => r.Refund.PaymentId).Distinct().ToArray();
        // Even a broken allocation link must never fall through to the unrecorded direct gateway.
        var allocations = await db.Payments.Where(p => paymentIds.Contains(p.Id) &&
                db.ConnectingPurchaseLegs.Any(l => l.BookingId == p.BookingId || l.AllocationPaymentId == p.Id))
            .Select(p => p.Id).ToHashSetAsync(CancellationToken.None);
        var connecting = new ConnectingRefundService(scopes, logger);
        foreach (var (refund, gatewayReference) in refunds)
        {
            if (allocations.Contains(refund.PaymentId))
            {
                await connecting.ProcessAsync(refund.Id, CancellationToken.None);
                // The worker or a concurrent sweep may have finished in another context.
                await db.Refunds.Entry(refund).ReloadAsync(CancellationToken.None);
                continue;
            }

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
