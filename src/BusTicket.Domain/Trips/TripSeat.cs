using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;

namespace BusTicket.Domain.Trips;

/// <summary>
/// One seat of a trip's inventory, copied from the bus type template when the trip is created.
/// <see cref="Version"/> is the concurrency token: SQLite has no rowversion, so every state change
/// increments it explicitly (the claim/sell/release transitions arrive in phase 4).
/// </summary>
public sealed class TripSeat
{
    private TripSeat()
    {
        // Used by EF Core.
    }

    internal TripSeat(Guid tripId, BusTypeSeat template)
    {
        Id = Guid.CreateVersion7();
        TripId = tripId;
        SeatNumber = template.SeatNumber;
        Row = template.Row;
        Column = template.Column;
        AdjacentSeatNumber = template.AdjacentSeatNumber;
        Status = TripSeatStatus.Available;
    }

    public Guid Id { get; private set; }

    public Guid TripId { get; private set; }

    public int SeatNumber { get; private set; }

    public int Row { get; private set; }

    public int Column { get; private set; }

    public int? AdjacentSeatNumber { get; private set; }

    public TripSeatStatus Status { get; private set; }

    /// <summary>Set while the seat is pending or sold; used by the adjacent-seat gender rule.</summary>
    public Gender? OccupantGender { get; private set; }

    /// <summary>The booking holding the seat while pending or sold (phase 4).</summary>
    public Guid? BookingId { get; private set; }

    public int Version { get; private set; }
}
