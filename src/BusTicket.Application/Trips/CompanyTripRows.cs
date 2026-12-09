using BusTicket.Application.Abstractions;
using BusTicket.Application.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;

namespace BusTicket.Application.Trips;

/// <summary>
/// The company's view of a trip (<see cref="CompanyTripDto"/>), shared by the trip list and the company summary:
/// a flat projection EF can filter, sort and page in SQL before it is mapped to the DTO.
/// </summary>
internal static class CompanyTripRows
{
    public static IQueryable<CompanyTripRow> Query(IApplicationDbContext db, IQueryable<Trip> trips) =>
        from trip in trips
        join bus in db.Buses on trip.BusId equals bus.Id
        join origin in db.Cities on trip.OriginCityId equals origin.Id
        join destination in db.Cities on trip.DestinationCityId equals destination.Id
        select new CompanyTripRow
        {
            Id = trip.Id,
            OriginCityId = origin.Id,
            OriginCityName = origin.Name,
            DestinationCityId = destination.Id,
            DestinationCityName = destination.Name,
            BusId = bus.Id,
            BusPlateNumber = bus.PlateNumber,
            DepartureUtc = trip.DepartureUtc,
            ArrivalUtc = trip.ArrivalUtc,
            Price = trip.Price,
            ListPrice = trip.ListPrice,
            Status = trip.Status,
            TotalSeatCount = trip.Seats.Count(),
            TakenSeatCount = trip.Seats.Count(s => s.Status != TripSeatStatus.Available),
        };

    public static CompanyTripDto ToDto(CompanyTripRow r) => new(
        r.Id, r.OriginCityId, r.OriginCityName, r.DestinationCityId, r.DestinationCityName, r.BusId,
        PlateNumbers.Format(r.BusPlateNumber), r.DepartureUtc, r.ArrivalUtc, r.Price, r.ListPrice, r.Status.ToDto(),
        r.TotalSeatCount, r.TakenSeatCount);
}

internal sealed class CompanyTripRow
{
    public Guid Id { get; init; }

    public int OriginCityId { get; init; }

    public string OriginCityName { get; init; } = string.Empty;

    public int DestinationCityId { get; init; }

    public string DestinationCityName { get; init; } = string.Empty;

    public Guid BusId { get; init; }

    public string BusPlateNumber { get; init; } = string.Empty;

    public DateTime DepartureUtc { get; init; }

    public DateTime ArrivalUtc { get; init; }

    public decimal Price { get; init; }

    public decimal? ListPrice { get; init; }

    public TripStatus Status { get; init; }

    public int TotalSeatCount { get; init; }

    /// <summary>Pending payment or sold ("taken" for every rule).</summary>
    public int TakenSeatCount { get; init; }
}
