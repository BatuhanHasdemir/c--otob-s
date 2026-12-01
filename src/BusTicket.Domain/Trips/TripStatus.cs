namespace BusTicket.Domain.Trips;

public enum TripStatus
{
    Scheduled,
    Cancelled,
}

/// <summary>
/// "Taken" means <see cref="Pending"/> or <see cref="Sold"/>. Pending exists only while a payment
/// call is running (phase 4); it is not a user-visible hold.
/// </summary>
public enum TripSeatStatus
{
    Available,
    Pending,
    Sold,
}
