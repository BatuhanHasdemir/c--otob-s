using BusTicket.Application.Abstractions;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

/// <summary>What is on sale, summed up for the home page (phase 15). Public; no personal data.</summary>
public interface ITripHighlightsService
{
    /// <summary>
    /// Highlights of every bookable trip with at least one free seat, on any future day: the same trips the search can
    /// sell. See <see cref="TripHighlights"/> for what each part holds.
    /// </summary>
    Task<TripHighlightsDto> GetAsync(CancellationToken cancellationToken);
}

public sealed class TripHighlightsService(IApplicationDbContext db, IClock clock) : ITripHighlightsService
{
    public async Task<TripHighlightsDto> GetAsync(CancellationToken cancellationToken)
    {
        // One flat row per trip, grouped in C#: the Turkish day of a departure follows the zone's rules, which SQLite
        // does not know, and at this project's size (a few thousand trips on sale) the rows are small.
        var trips = await (
                from trip in PublicTrips.Bookable(db, clock.UtcNow)
                where trip.Seats.Any(s => s.Status == TripSeatStatus.Available)
                join company in db.Companies on trip.CompanyId equals company.Id
                join origin in db.Cities on trip.OriginCityId equals origin.Id
                join destination in db.Cities on trip.DestinationCityId equals destination.Id
                select new HighlightTrip(
                    company.Id,
                    company.Name,
                    origin.Id,
                    origin.Name,
                    destination.Id,
                    destination.Name,
                    trip.DepartureUtc,
                    trip.Price,
                    trip.ListPrice))
            .ToListAsync(cancellationToken);

        return TripHighlights.Build(trips);
    }
}
