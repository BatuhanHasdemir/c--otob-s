using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;

namespace BusTicket.Domain.Trips;

/// <summary>
/// A direct A→B trip of a company's bus. On creation the bus type's seat template is copied into
/// the trip's own seat inventory (<see cref="TripSeat"/>), so later template edits never touch it.
/// </summary>
public sealed class Trip : ICompanyOwned
{
    public const decimal MaxPrice = 100_000m;
    public const string AlreadyCancelledCode = "trip_already_cancelled";
    public const string DepartedCode = "trip_departed";

    private readonly List<TripSeat> _seats = [];

    private Trip()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid BusId { get; private set; }

    public int OriginCityId { get; private set; }

    public int DestinationCityId { get; private set; }

    public DateTime DepartureUtc { get; private set; }

    public DateTime ArrivalUtc { get; private set; }

    /// <summary>Price per seat in TRY (stored as kuruş).</summary>
    public decimal Price { get; private set; }

    public TripStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public IReadOnlyList<TripSeat> Seats => _seats;

    public static Trip Schedule(
        Guid companyId,
        Bus bus,
        BusType busType,
        int originCityId,
        int destinationCityId,
        TripSlot slot,
        decimal price,
        DateTime nowUtc)
    {
        var trip = new Trip
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Status = TripStatus.Scheduled,
            CreatedAtUtc = nowUtc,
        };
        trip.Apply(bus, busType, originCityId, destinationCityId, slot, price);
        return trip;
    }

    /// <summary>
    /// Changes route, time, bus and price and copies the (new) bus's seat template again.
    /// Only allowed while the trip is scheduled and no seat is taken; afterwards only cancellation is possible.
    /// </summary>
    public void Reschedule(
        Bus bus, BusType busType, int originCityId, int destinationCityId, TripSlot slot, decimal price)
    {
        if (Status != TripStatus.Scheduled || HasTakenSeats)
        {
            throw new DomainException("trip_not_editable", "Only a scheduled trip without sales can be changed.");
        }

        Apply(bus, busType, originCityId, destinationCityId, slot, price);
    }

    /// <summary>
    /// Scheduled → Cancelled by the company (PLAN.md §5.4). A departed trip cannot be cancelled. The caller
    /// cancels the active tickets and refunds them in full; seats keep their last state as history.
    /// </summary>
    public void Cancel(DateTime nowUtc)
    {
        if (Status == TripStatus.Cancelled)
        {
            throw new DomainException(AlreadyCancelledCode, "The trip is already cancelled.");
        }

        if (DepartureUtc <= nowUtc)
        {
            throw new DomainException(DepartedCode, "A departed trip cannot be cancelled.");
        }

        Status = TripStatus.Cancelled;
    }

    /// <summary>True when any seat is pending payment or sold.</summary>
    public bool HasTakenSeats => _seats.Any(s => s.Status != TripSeatStatus.Available);

    /// <summary>Scheduled and not yet departed (the company's activity is checked by the caller).</summary>
    public bool IsBookable(DateTime nowUtc) => Status == TripStatus.Scheduled && DepartureUtc > nowUtc;

    private void Apply(Bus bus, BusType busType, int originCityId, int destinationCityId, TripSlot slot, decimal price)
    {
        if (bus.CompanyId != CompanyId || busType.CompanyId != CompanyId || bus.BusTypeId != busType.Id)
        {
            throw new DomainException("bus_of_another_company", "The bus does not belong to this company.");
        }

        if (!bus.IsActive)
        {
            throw new DomainException("bus_inactive", "An inactive bus cannot be assigned to a trip.");
        }

        if (originCityId == destinationCityId)
        {
            throw new DomainException("same_origin_and_destination", "Origin and destination must be different cities.");
        }

        if (slot.ArrivalUtc <= slot.DepartureUtc)
        {
            throw new DomainException("invalid_duration", "Arrival must be after departure.");
        }

        if (price <= 0 || price > MaxPrice || decimal.Round(price, 2) != price)
        {
            throw new DomainException("invalid_price", $"Price must be between 0.01 and {MaxPrice} TRY with at most two decimals.");
        }

        BusId = bus.Id;
        OriginCityId = originCityId;
        DestinationCityId = destinationCityId;
        DepartureUtc = slot.DepartureUtc;
        ArrivalUtc = slot.ArrivalUtc;
        Price = price;

        _seats.Clear();
        _seats.AddRange(busType.Seats.Select(seat => new TripSeat(Id, seat)));
    }
}
