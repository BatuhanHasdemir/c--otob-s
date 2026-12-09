using BusTicket.Application.Abstractions;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

/// <summary>
/// The public view of trips, shared by the search (<see cref="TripSearchService"/>) and the home page's highlights
/// (<see cref="TripHighlightsService"/>) so that both mean the same by "on sale".
/// </summary>
internal static class PublicTrips
{
    /// <summary>
    /// Deliberately crosses companies (the isolation filter would hide everything from an anonymous caller). Only
    /// scheduled, not yet departed trips of active companies are bookable.
    /// </summary>
    public static IQueryable<Trip> Bookable(IApplicationDbContext db, DateTime nowUtc) =>
        db.Trips
            .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .Where(t => t.Status == TripStatus.Scheduled
                && t.DepartureUtc > nowUtc
                && db.Companies.Any(c => c.Id == t.CompanyId && c.IsActive));
}
