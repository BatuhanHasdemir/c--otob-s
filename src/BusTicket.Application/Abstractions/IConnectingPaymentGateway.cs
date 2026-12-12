using BusTicket.Domain.Bookings;

namespace BusTicket.Application.Abstractions;

public interface IConnectingPaymentGateway
{
    Task<SimulatedPurchaseOperation?> FindAsync(PurchaseOperationKind kind, Guid businessKey, CancellationToken ct);
    Task ChargeAsync(Guid purchaseId, decimal amount, string token, CancellationToken ct);
    Task CompensateAsync(Guid purchaseId, CancellationToken ct);
}
