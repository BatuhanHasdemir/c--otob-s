using BusTicket.Application.Abstractions;
using BusTicket.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BusTicket.Application.Bookings;

public sealed class ConnectingPurchaseRecovery(IServiceScopeFactory scopes, IClock clock, ILogger<ConnectingPurchaseRecovery> logger)
{
    public async Task ReconcileAsync(Guid id, CancellationToken ct)
    {
        await using (var scope = scopes.CreateAsyncScope())
        {
            if (await scope.ServiceProvider.GetRequiredService<ConnectingPurchaseSettlement>().SettleAsync(id, ct)
                != ConnectingPurchaseState.CompensationPending)
                return;
        }
        await using (var scope = scopes.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IConnectingPaymentGateway>().CompensateAsync(id, ct);
        await using var finish = scopes.CreateAsyncScope();
        await finish.ServiceProvider.GetRequiredService<ConnectingPurchaseSettlement>().FinishCompensationAsync(id, ct);
    }

    public async Task SweepOnceAsync(CancellationToken ct)
    {
        Guid? after = null;
        while (!ct.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var now = clock.UtcNow;
            var query = db.ConnectingPurchases.Where(p => p.State == ConnectingPurchaseState.CompensationPending ||
                (p.State == ConnectingPurchaseState.Pending && (p.ExpiresUtc <= now || db.SimulatedPurchaseOperations.Any(
                    o => o.Kind == PurchaseOperationKind.Charge && o.BusinessKey == p.Id))));
            if (after.HasValue)
                query = query.Where(p => p.Id.CompareTo(after.Value) > 0);
            var ids = await query.OrderBy(p => p.Id).Select(p => p.Id).Take(64).ToListAsync(ct);
            if (ids.Count == 0)
                break;
            foreach (var id in ids)
            {
                try
                {
                    await ReconcileAsync(id, ct);
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning(e, "Connecting purchase {PurchaseId} requires another recovery attempt", id);
                }
            }
            if (ids.Count < 64)
                break;
            after = ids[^1];
        }
        await new ConnectingRefundService(scopes, logger).SweepAsync(ct);
    }
}
