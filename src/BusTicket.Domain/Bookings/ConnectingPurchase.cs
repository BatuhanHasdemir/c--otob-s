using BusTicket.Domain.Common;

namespace BusTicket.Domain.Bookings;

public enum ConnectingPurchaseState { Pending, Confirmed, Declined, Expired, CompensationPending, Compensated, CompensationFailed }

public sealed class ConnectingPurchase
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; init; }
    public required string Key { get; init; }
    public required string RequestHash { get; init; }
    public ConnectingPurchaseState State { get; private set; }
    public string? FailureCode { get; private set; }
    public DateTime CreatedUtc { get; init; }
    public DateTime ExpiresUtc { get; init; }
    public decimal Total { get; init; }
    public int Version { get; private set; }

    public void Expire(string code)
    {
        if (State != ConnectingPurchaseState.Pending)
            throw new InvalidOperationException("Only a pending purchase can expire.");
        State = ConnectingPurchaseState.Expired;
        FailureCode = code;
        Version++;
    }
}

public sealed class ConnectingPurchaseLeg
{
    public Guid PurchaseId { get; init; }
    public int Position { get; init; }
    public Guid BookingId { get; init; }
    public Guid? AllocationPaymentId { get; init; }
    public Guid CompanyId { get; init; }
    public decimal UnitPrice { get; init; }
    public int OriginCityId { get; init; }
    public int DestinationCityId { get; init; }
    public DateTime DepartureUtc { get; init; }
    public DateTime ArrivalUtc { get; init; }
}

public sealed record ConnectingPassenger(Guid PurchaseId, int Position, string FullName, Gender Gender,
    int FirstSeat, int SecondSeat);
