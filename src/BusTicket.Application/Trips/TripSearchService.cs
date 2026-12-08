using BusTicket.Application.Abstractions;
using BusTicket.Application.Common;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

/// <summary>Anonymous trip search and seat map (PLAN.md §5.6).</summary>
public interface ITripSearchService
{
    Task<PagedResult<TripSummaryDto>> SearchAsync(TripSearchQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// The Europe/Istanbul days of the query's range on which <see cref="SearchAsync"/> would list at least one trip
    /// of the route, earliest first.
    /// </summary>
    Task<IReadOnlyList<TripDateDto>> GetDatesAsync(TripDateQuery query, CancellationToken cancellationToken);

    /// <summary>Seats of a bookable trip, without personal data. Other trips are 404.</summary>
    Task<SeatMapDto> GetSeatMapAsync(Guid tripId, CancellationToken cancellationToken);
}

public sealed class TripSearchService(IApplicationDbContext db, IClock clock) : ITripSearchService
{
    public async Task<PagedResult<TripSummaryDto>> SearchAsync(TripSearchQuery query, CancellationToken cancellationToken)
    {
        var (startUtc, endUtc) = TurkeyTime.DayRangeUtc(query.Date!.Value);
        var trips = BookableTrips(clock.UtcNow).Where(t =>
            t.OriginCityId == query.OriginCityId
            && t.DestinationCityId == query.DestinationCityId
            && t.DepartureUtc >= startUtc
            && t.DepartureUtc < endUtc);

        var total = await trips.CountAsync(cancellationToken);
        var rows = await Summaries(trips)
            .OrderBy(r => r.DepartureUtc)
            .ThenBy(r => r.TripId)
            .Skip((query.Page - 1) * query.Size)
            .Take(query.Size)
            .ToListAsync(cancellationToken);

        return new PagedResult<TripSummaryDto>(rows.Select(ToDto).ToList(), query.Page, query.Size, total);
    }

    public async Task<IReadOnlyList<TripDateDto>> GetDatesAsync(TripDateQuery query, CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var from = query.From ?? TurkeyTime.ToLocalDate(nowUtc);
        var startUtc = TurkeyTime.DayRangeUtc(from).StartUtc;
        var endUtc = TurkeyTime.DayRangeUtc(from.AddDays(query.Days - 1)).EndUtc;

        var trips = await BookableTrips(nowUtc)
            .Where(t => t.OriginCityId == query.OriginCityId
                && t.DestinationCityId == query.DestinationCityId
                && t.DepartureUtc >= startUtc
                && t.DepartureUtc < endUtc)
            .Select(t => new
            {
                t.DepartureUtc,
                t.Price,
                FreeSeats = t.Seats.Count(s => s.Status == TripSeatStatus.Available),
            })
            .ToListAsync(cancellationToken);

        // Grouped here rather than in SQL: the Turkish calendar day of a UTC time follows the zone's rules, which
        // SQLite does not know. One route over at most two months is a small set.
        return trips
            .GroupBy(t => TurkeyTime.ToLocalDate(t.DepartureUtc))
            .OrderBy(day => day.Key)
            .Select(day => new TripDateDto(day.Key, day.Count(), day.Min(t => t.Price), day.Sum(t => t.FreeSeats)))
            .ToList();
    }

    public async Task<SeatMapDto> GetSeatMapAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var summary = await Summaries(BookableTrips(clock.UtcNow).Where(t => t.Id == tripId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound("Trip not found.");

        var seats = await db.TripSeats
            .AsNoTracking()
            .Where(s => s.TripId == tripId)
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Column)
            .Select(s => new { s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber, s.Status, s.OccupantGender })
            .ToListAsync(cancellationToken);

        // The adjacent-seat rule is evaluated here, by the domain policy, so the client only renders the result.
        var snapshots = seats.ToDictionary(
            s => s.SeatNumber,
            s => new SeatSnapshot(s.SeatNumber, s.AdjacentSeatNumber, s.Status != TripSeatStatus.Available, s.OccupantGender));

        return new SeatMapDto(
            ToDto(summary),
            seats.Select(s => new SeatMapSeatDto(
                s.SeatNumber,
                s.Row,
                s.Column,
                s.AdjacentSeatNumber,
                s.Status == TripSeatStatus.Available ? SeatAvailability.Available : SeatAvailability.Unavailable,
                s.Status == TripSeatStatus.Available ? null : s.OccupantGender?.ToDto(),
                SeatSelectionPolicy.RequiredGender(snapshots[s.SeatNumber], snapshots)?.ToDto())).ToList());
    }

    /// <summary>
    /// Public view: deliberately crosses companies (the isolation filter would hide everything from an
    /// anonymous caller). Only scheduled, not yet departed trips of active companies are bookable.
    /// </summary>
    private IQueryable<Trip> BookableTrips(DateTime nowUtc) =>
        db.Trips
            .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .Where(t => t.Status == TripStatus.Scheduled
                && t.DepartureUtc > nowUtc
                && db.Companies.Any(c => c.Id == t.CompanyId && c.IsActive));

    private IQueryable<SummaryRow> Summaries(IQueryable<Trip> trips) =>
        from trip in trips
        join company in db.Companies on trip.CompanyId equals company.Id
        join origin in db.Cities on trip.OriginCityId equals origin.Id
        join destination in db.Cities on trip.DestinationCityId equals destination.Id
        select new SummaryRow
        {
            TripId = trip.Id,
            CompanyName = company.Name,
            OriginCityId = origin.Id,
            OriginCityName = origin.Name,
            DestinationCityId = destination.Id,
            DestinationCityName = destination.Name,
            DepartureUtc = trip.DepartureUtc,
            ArrivalUtc = trip.ArrivalUtc,
            Price = trip.Price,
            AvailableSeatCount = trip.Seats.Count(s => s.Status == TripSeatStatus.Available),
            TotalSeatCount = trip.Seats.Count(),
        };

    private static TripSummaryDto ToDto(SummaryRow r) => new(
        r.TripId, r.CompanyName, r.OriginCityId, r.OriginCityName, r.DestinationCityId, r.DestinationCityName,
        r.DepartureUtc, r.ArrivalUtc, r.Price, r.AvailableSeatCount, r.TotalSeatCount);

    /// <summary>Flat projection EF can sort and page in SQL before mapping to the DTO.</summary>
    private sealed class SummaryRow
    {
        public Guid TripId { get; init; }

        public string CompanyName { get; init; } = string.Empty;

        public int OriginCityId { get; init; }

        public string OriginCityName { get; init; } = string.Empty;

        public int DestinationCityId { get; init; }

        public string DestinationCityName { get; init; } = string.Empty;

        public DateTime DepartureUtc { get; init; }

        public DateTime ArrivalUtc { get; init; }

        public decimal Price { get; init; }

        public int AvailableSeatCount { get; init; }

        public int TotalSeatCount { get; init; }
    }
}
