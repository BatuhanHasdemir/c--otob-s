using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;

namespace BusTicket.Domain.Trips;

/// <summary>
/// One seat of a trip's inventory, copied from the bus type template when the trip is created.
/// <see cref="Version"/> is the concurrency token: SQLite has no rowversion, so every state change
/// (and <see cref="Touch"/>) increments it explicitly and EF checks it in the UPDATE's WHERE clause.
/// </summary>
public sealed class TripSeat
{
    public const string UnavailableCode = "seat_unavailable";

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

    /// <summary>The booking holding the seat while pending or sold.</summary>
    public Guid? BookingId { get; private set; }

    public int Version { get; private set; }

    /// <summary>"Taken" for every rule: pending payment or sold.</summary>
    public bool IsTaken => Status != TripSeatStatus.Available;

    /// <summary>Available → Pending for the duration of the payment call.</summary>
    public void Claim(Guid bookingId, Gender occupantGender)
    {
        if (Status != TripSeatStatus.Available)
        {
            throw new DomainException(UnavailableCode, $"Seat {SeatNumber} is not available.");
        }

        Status = TripSeatStatus.Pending;
        OccupantGender = occupantGender;
        BookingId = bookingId;
        Version++;
    }

    /// <summary>Pending → Sold after a successful payment, only for the booking that claimed it.</summary>
    public void MarkSold(Guid bookingId)
    {
        EnsurePendingFor(bookingId);
        Status = TripSeatStatus.Sold;
        Version++;
    }

    /// <summary>Pending → Available when the payment failed or the booking expired.</summary>
    public void Release(Guid bookingId)
    {
        EnsurePendingFor(bookingId);
        Status = TripSeatStatus.Available;
        OccupantGender = null;
        BookingId = null;
        Version++;
    }

    /// <summary>
    /// Sold → Available when the passenger cancels the ticket (PLAN.md §5.3): the seat can be sold again.
    /// The adjacent-seat rule is not re-evaluated for the neighbours (it applies only at purchase, §5.1).
    /// </summary>
    public void Vacate(Guid bookingId)
    {
        if (Status != TripSeatStatus.Sold || BookingId != bookingId)
        {
            throw new DomainException("invalid_seat_transition", $"Seat {SeatNumber} is not sold to this booking.");
        }

        Status = TripSeatStatus.Available;
        OccupantGender = null;
        BookingId = null;
        Version++;
    }

    /// <summary>
    /// Bumps the version without changing anything else. Claiming a seat touches its neighbour so that
    /// two concurrent claims of adjacent seats (each passing the gender rule on its own) conflict.
    /// </summary>
    public void Touch() => Version++;

    private void EnsurePendingFor(Guid bookingId)
    {
        if (Status != TripSeatStatus.Pending || BookingId != bookingId)
        {
            throw new DomainException(
                "invalid_seat_transition", $"Seat {SeatNumber} is not pending for this booking.");
        }
    }
}
