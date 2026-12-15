using BusTicket.Application.Abstractions;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

/// <summary>
/// The trips a connecting journey can be made of. Shared by the search of one day (<see cref="ConnectingTripSearchService"/>)
/// and by the days and routes the search box shows (<see cref="JourneySearchService"/>, phase 20), so that a day or a city
/// offered there always has the journeys the search then lists.
/// </summary>
internal static class ConnectingTripLegs
{
    /// <summary>
    /// Scheduled trips of active companies that have not left and still have a free seat. Deliberately crosses companies:
    /// the isolation filter would hide everything from an anonymous caller.
    /// </summary>
    public static IQueryable<Trip> Eligible(IApplicationDbContext db, DateTime nowUtc) =>
        db.Trips.AsNoTracking().IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureUtc > nowUtc
                && t.Seats.Any(s => s.Status == TripSeatStatus.Available)
                && db.Companies.Any(c => c.Id == t.CompanyId && c.IsActive));

    /// <summary>
    /// The trips as legs, with their company, cities, fare and free seats. More than
    /// <see cref="ConnectingTripSearchOptions.CandidateLimit"/> of them is refused with 422 rather than answered in part.
    /// </summary>
    public static async Task<List<ConnectingTripLegDto>> ReadAsync(
        IApplicationDbContext db, IQueryable<Trip> trips, CancellationToken token)
    {
        var projection =
            from t in trips
            join c in db.Companies on t.CompanyId equals c.Id
            join origin in db.Cities on t.OriginCityId equals origin.Id
            join dest in db.Cities on t.DestinationCityId equals dest.Id
            where c.IsActive
            select new ConnectingTripLegDto(t.Id, c.Name, origin.Id, origin.Name, dest.Id, dest.Name,
                t.DepartureUtc, t.ArrivalUtc, t.Price, t.Seats.Count(s => s.Status == TripSeatStatus.Available));
        var rows = await projection.Take(ConnectingTripSearchOptions.CandidateLimit + 1).ToListAsync(token);
        if (rows.Count > ConnectingTripSearchOptions.CandidateLimit)
            throw ConnectingTripSearchOptions.LimitExceeded();
        return rows;
    }
}
