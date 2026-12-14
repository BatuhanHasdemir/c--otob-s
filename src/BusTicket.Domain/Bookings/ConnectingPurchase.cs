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
    public string? LegFailureJson { get; private set; }
    public DateTime CreatedUtc { get; init; }
    public DateTime ExpiresUtc { get; init; }
    public decimal Total { get; init; }
    public int Version { get; private set; }

    public void Expire(string code)
    {
        Transition(ConnectingPurchaseState.Expired, code);
    }

    public void Transition(ConnectingPurchaseState next, string? code = null, string? legFailureJson = null)
    {
        var allowed = State switch
        {
            ConnectingPurchaseState.Pending => next is ConnectingPurchaseState.Confirmed or ConnectingPurchaseState.Declined
                or ConnectingPurchaseState.CompensationPending or ConnectingPurchaseState.Expired,
            ConnectingPurchaseState.CompensationPending => next is ConnectingPurchaseState.Compensated or ConnectingPurchaseState.CompensationFailed,
            _ => false,
        };
        if (!allowed)
            throw new InvalidOperationException("Invalid purchase transition.");
        if (next == ConnectingPurchaseState.CompensationPending)
            LegFailureJson = legFailureJson;
        State = next;
        FailureCode = code;
        Version++;
    }
}

public sealed class ConnectingPurchaseLeg
{
    public Guid PurchaseId { get; init; }
    public int Position { get; init; }
    public Guid BookingId { get; init; }
    public Guid? AllocationPaymentId { get; private set; }
    public void Allocate(Payment payment)
    {
        if (AllocationPaymentId != null || payment.BookingId != BookingId)
            throw new InvalidOperationException("Invalid payment allocation.");
        AllocationPaymentId = payment.Id;
    }
    public Guid CompanyId { get; init; }
    public decimal UnitPrice { get; init; }
    public int OriginCityId { get; init; }
    public int DestinationCityId { get; init; }
    public DateTime DepartureUtc { get; init; }
    public DateTime ArrivalUtc { get; init; }
}

public sealed record ConnectingPassenger(Guid PurchaseId, int Position, string FullName, Gender Gender,
    int FirstSeat, int SecondSeat);
