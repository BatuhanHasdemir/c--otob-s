namespace BusTicket.Domain.Bookings;

public enum PurchaseOperationKind { Charge, Compensation, TicketRefund }

public sealed class SimulatedPurchaseOperation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public PurchaseOperationKind Kind { get; init; }
    public Guid BusinessKey { get; init; }
    public Guid PurchaseId { get; init; }
    public decimal Amount { get; init; }
    public Guid? ChargeId { get; init; }
    public bool Succeeded { get; init; }
    public string? Reference { get; init; }
    public string? FailureCode { get; init; }
    public DateTime CreatedUtc { get; init; }
}
