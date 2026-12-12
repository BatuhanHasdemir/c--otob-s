using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BusTicket.Infrastructure.Payments;

// The simulator only proposes a result. Its financial effect begins at the SQLite commit.
public sealed class RecordedSimulatedGateway(IApplicationDbContext db, IPaymentGateway simulator, IClock clock,
    IOptions<PaymentOptions> options) : IConnectingPaymentGateway
{
    public Task<SimulatedPurchaseOperation?> FindAsync(PurchaseOperationKind kind, Guid businessKey, CancellationToken ct) =>
        db.SimulatedPurchaseOperations.AsNoTracking().SingleOrDefaultAsync(o => o.Kind == kind && o.BusinessKey == businessKey, ct);

    public async Task ChargeAsync(Guid purchaseId, decimal amount, string token, CancellationToken ct)
    {
        var purchase = await ReadAsync(purchaseId, ct);
        if (purchase.Total != amount)
            throw new InvalidOperationException("Charge amount differs from the purchase.");
        if (await HasChargeAsync(purchase, ct) || !CanCharge(purchase))
            return;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.Timeout);
        var result = await simulator.ChargeAsync(new(purchaseId, amount, token), timeout.Token);
        if (result.Succeeded && string.IsNullOrWhiteSpace(result.GatewayReference))
            throw new PaymentGatewayException("Missing charge reference.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        purchase = await ReadAsync(purchaseId, ct);
        if (await HasChargeAsync(purchase, ct) || !CanCharge(purchase))
            return;
        // The operation timestamp itself must still be inside the reservation window.
        var chargeTime = clock.UtcNow;
        if (chargeTime >= purchase.ExpiresUtc)
            return;
        db.SimulatedPurchaseOperations.Add(new()
        {
            Kind = PurchaseOperationKind.Charge, BusinessKey = purchaseId, PurchaseId = purchaseId, Amount = amount,
            Succeeded = result.Succeeded, Reference = result.GatewayReference, FailureCode = result.FailureCode,
            CreatedUtc = chargeTime,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task CompensateAsync(Guid purchaseId, CancellationToken ct)
    {
        var purchase = await ReadAsync(purchaseId, ct);
        if (purchase.State != ConnectingPurchaseState.CompensationPending ||
            await FindAsync(PurchaseOperationKind.Compensation, purchaseId, ct) != null)
            return;
        var charge = await FindAsync(PurchaseOperationKind.Charge, purchaseId, ct);
        if (charge is not { Succeeded: true, Reference: not null } || charge.Amount != purchase.Total)
            throw new InvalidOperationException("Compensation requires a matching successful charge.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Value.Timeout);
        var result = await simulator.RefundAsync(new(charge.Reference, charge.Amount), timeout.Token);
        if (result.Succeeded && string.IsNullOrWhiteSpace(result.RefundReference))
            throw new PaymentGatewayException("Missing compensation reference.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if ((await ReadAsync(purchaseId, ct)).State != ConnectingPurchaseState.CompensationPending ||
            await FindAsync(PurchaseOperationKind.Compensation, purchaseId, ct) != null)
            return;
        db.SimulatedPurchaseOperations.Add(new()
        {
            Kind = PurchaseOperationKind.Compensation, BusinessKey = purchaseId, PurchaseId = purchaseId,
            ChargeId = charge.Id, Amount = charge.Amount, Succeeded = result.Succeeded, Reference = result.RefundReference,
            FailureCode = result.Succeeded ? null : "compensation_failed", CreatedUtc = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<bool> HasChargeAsync(ConnectingPurchase purchase, CancellationToken ct)
    {
        var charge = await FindAsync(PurchaseOperationKind.Charge, purchase.Id, ct);
        if (charge != null && (charge.PurchaseId != purchase.Id || charge.Amount != purchase.Total))
            throw new InvalidOperationException("Stored charge differs from the purchase.");
        return charge != null;
    }

    private bool CanCharge(ConnectingPurchase purchase) =>
        purchase.State == ConnectingPurchaseState.Pending && clock.UtcNow < purchase.ExpiresUtc;

    private Task<ConnectingPurchase> ReadAsync(Guid id, CancellationToken ct) =>
        db.ConnectingPurchases.AsNoTracking().SingleAsync(p => p.Id == id, ct);
}
