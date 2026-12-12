using BusTicket.Application.Abstractions;
using BusTicket.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Bookings;

internal sealed class ConnectingRefundService(IServiceScopeFactory scopes, ILogger logger)
{
    public async Task SweepAsync(CancellationToken ct)
    {
        const int batchSize = 64;
        Guid? after = null;
        while (!ct.IsCancellationRequested)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            var query = from r in db.Refunds
                        join leg in db.ConnectingPurchaseLegs on r.PaymentId equals leg.AllocationPaymentId
                        join p in db.ConnectingPurchases on leg.PurchaseId equals p.Id
                        where r.Status == RefundStatus.Pending && r.TicketId != null && p.State == ConnectingPurchaseState.Confirmed
                        select r.Id;
            if (after.HasValue)
                query = query.Where(id => id.CompareTo(after.Value) > 0);
            var ids = await query.OrderBy(id => id).Take(batchSize).ToListAsync(ct);
            foreach (var id in ids)
                await ProcessAsync(id, ct);
            if (ids.Count < batchSize)
                return;
            after = ids[^1];
        }
    }

    public async Task ProcessAsync(Guid id, CancellationToken ct)
    {
        try
        {
            await using (var scope = scopes.CreateAsyncScope())
                await RecordAsync(scope.ServiceProvider, id, ct);

            // A crash between commits leaves the instruction Pending with a definitive ledger entry.
            await using var finish = scopes.CreateAsyncScope();
            var db = finish.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var refund = await db.Refunds.SingleAsync(r => r.Id == id, ct);
            if (refund.Status != RefundStatus.Pending)
                return;
            var operation = await finish.ServiceProvider.GetRequiredService<IConnectingPaymentGateway>()
                .FindAsync(PurchaseOperationKind.TicketRefund, id, ct);
            if (operation == null)
                return;
            await ValidateAsync(db, refund, operation, ct);
            if (operation.Succeeded)
                refund.MarkSucceeded();
            else
                refund.MarkFailed();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Connecting refund {RefundId} requires reconciliation", id);
        }
    }

    private static async Task RecordAsync(IServiceProvider services, Guid id, CancellationToken ct)
    {
        var db = services.GetRequiredService<IApplicationDbContext>();
        var ledger = services.GetRequiredService<IConnectingPaymentGateway>();
        var request = await (from r in db.Refunds
                             join payment in db.Payments on r.PaymentId equals payment.Id
                             where r.Id == id && r.Status == RefundStatus.Pending
                             select new RefundRequest(payment.GatewayReference!, r.Amount)).SingleOrDefaultAsync(ct);
        if (request == null || await ledger.FindAsync(PurchaseOperationKind.TicketRefund, id, ct) != null)
            return;

        // Like B2, the simulator only proposes an outcome outside the SQLite write lock.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(services.GetRequiredService<IOptions<PaymentOptions>>().Value.Timeout);
        var result = await services.GetRequiredService<IPaymentGateway>().RefundAsync(request, timeout.Token);
        if (result.Succeeded && string.IsNullOrWhiteSpace(result.RefundReference))
            throw new PaymentGatewayException("Missing ticket refund reference.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var refund = await db.Refunds.AsNoTracking().SingleAsync(r => r.Id == id, ct);
        if (refund.Status != RefundStatus.Pending || await ledger.FindAsync(PurchaseOperationKind.TicketRefund, id, ct) != null)
            return;
        var charge = await ValidateAsync(db, refund, null, ct);
        if (request.Amount != refund.Amount || request.GatewayReference != charge.Reference)
            throw new InvalidOperationException("Refund instruction changed.");
        db.SimulatedPurchaseOperations.Add(new()
        {
            Kind = PurchaseOperationKind.TicketRefund, BusinessKey = id, PurchaseId = charge.PurchaseId,
            ChargeId = charge.Id, Amount = refund.Amount, Succeeded = result.Succeeded,
            Reference = result.RefundReference, FailureCode = result.Succeeded ? null : "refund_failed",
            CreatedUtc = services.GetRequiredService<IClock>().UtcNow,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static async Task<SimulatedPurchaseOperation> ValidateAsync(IApplicationDbContext db, Refund refund,
        SimulatedPurchaseOperation? existing, CancellationToken ct)
    {
        var row = await (from leg in db.ConnectingPurchaseLegs
                         join p in db.ConnectingPurchases on leg.PurchaseId equals p.Id
                         join b in db.Bookings on leg.BookingId equals b.Id
                         join payment in db.Payments on b.Id equals payment.BookingId
                         join ticket in db.Tickets on b.Id equals ticket.BookingId
                         join trip in db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation]) on b.TripId equals trip.Id
                         join charge in db.SimulatedPurchaseOperations on p.Id equals charge.BusinessKey
                         where leg.AllocationPaymentId == refund.PaymentId && payment.Id == refund.PaymentId &&
                             ticket.Id == refund.TicketId && ticket.Status != TicketStatus.Active && ticket.Price == leg.UnitPrice &&
                             b.UserId == p.UserId && trip.CompanyId == leg.CompanyId && b.Status == BookingStatus.Confirmed &&
                             p.State == ConnectingPurchaseState.Confirmed && payment.Status == PaymentStatus.Succeeded &&
                             payment.Amount == b.TotalAmount && payment.GatewayReference == charge.Reference &&
                             charge.Kind == PurchaseOperationKind.Charge && charge.PurchaseId == p.Id &&
                             charge.Succeeded && charge.Amount == p.Total
                         select new { Charge = charge, payment.Amount, ticket.Price }).SingleAsync(ct);
        var chargeRow = row.Charge;
        if (refund.Amount <= 0 || refund.Amount > row.Price || refund.Amount != RefundPolicy.Amount(row.Price, refund.RatePercent) ||
            existing != null && (existing.PurchaseId != chargeRow.PurchaseId || existing.ChargeId != chargeRow.Id ||
                existing.Amount != refund.Amount || existing.Succeeded && string.IsNullOrWhiteSpace(existing.Reference)))
            throw new InvalidOperationException("Inconsistent ticket refund.");

        // Include committed operations whose instructions have not yet been marked Succeeded.
        var prior = await (from op in db.SimulatedPurchaseOperations
                           join r in db.Refunds on op.BusinessKey equals r.Id into instructions
                           from instruction in instructions.DefaultIfEmpty()
                           where op.ChargeId == chargeRow.Id && op.Succeeded &&
                               !(op.Kind == PurchaseOperationKind.TicketRefund && op.BusinessKey == refund.Id)
                           select new { op.Amount, PaymentId = (Guid?)instruction.PaymentId }).ToListAsync(ct);
        if (prior.Any(x => x.PaymentId == null) ||
            prior.Where(x => x.PaymentId == refund.PaymentId).Sum(x => x.Amount) + refund.Amount > row.Amount ||
            prior.Sum(x => x.Amount) + refund.Amount > chargeRow.Amount)
            throw new InvalidOperationException("Refund exceeds the allocation or charge.");
        return chargeRow;
    }
}
