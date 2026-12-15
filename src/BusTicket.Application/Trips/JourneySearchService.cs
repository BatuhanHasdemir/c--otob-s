using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Trips;

/// <summary>
/// The search as a passenger sees it (phase 20): a route's direct trips and, on a day without one, journeys of two trips
/// with one transfer, the "special trip" that still gets the passenger there. The rule lives here once, for the results,
/// for the days the search box marks and for the cities it offers, so the three never disagree.
/// </summary>
public interface IJourneySearchService
{
    /// <summary>
    /// The day's direct trips, full or not (<see cref="ITripSearchService.SearchAsync"/>). When the route has none that
    /// day, its connecting journeys instead (<see cref="IConnectingTripSearchService.SearchAsync"/>), paged the same way.
    /// </summary>
    Task<JourneySearchResultDto> SearchAsync(TripSearchQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// The days of the range on which <see cref="SearchAsync"/> lists something, earliest first: the days with direct
    /// trips (<see cref="ITripSearchService.GetDatesAsync"/>) and the days without one that have connecting journeys,
    /// marked <see cref="JourneyKind.Connecting"/>. When the range has too many trips to pair within the search's budget,
    /// only the days with direct trips.
    /// </summary>
    Task<IReadOnlyList<TripDateDto>> GetDatesAsync(TripDateQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// Every origin with a bookable trip, where its trips go on any future day however full, and the cities none of them
    /// goes to that a connecting journey reaches (<see cref="ConnectingRoutes"/>): the routes the search can find. The
    /// search box offers only these cities.
    /// </summary>
    Task<IReadOnlyList<RouteConnectionDto>> GetConnectionsAsync(CancellationToken cancellationToken);
}

public sealed class JourneySearchService(
    IApplicationDbContext db,
    IClock clock,
    IOptions<ConnectingTripSearchOptions> settings,
    ITripSearchService trips,
    IConnectingTripSearchService connecting) : IJourneySearchService
{
    public async Task<JourneySearchResultDto> SearchAsync(TripSearchQuery query, CancellationToken cancellationToken)
    {
        var direct = await trips.SearchAsync(query, cancellationToken);
        if (direct.TotalCount > 0)
        {
            return new JourneySearchResultDto(
                JourneyKind.Direct, direct, new PagedResult<ConnectingJourneyDto>([], query.Page, query.Size, 0));
        }

        var journeys = await connecting.SearchAsync(
            new ConnectingTripSearchQuery
            {
                OriginCityId = query.OriginCityId,
                DestinationCityId = query.DestinationCityId,
                Date = query.Date,
                Page = query.Page,
                Size = query.Size,
            },
            cancellationToken);
        return new JourneySearchResultDto(JourneyKind.Connecting, direct, journeys);
    }

    public async Task<IReadOnlyList<TripDateDto>> GetDatesAsync(TripDateQuery query, CancellationToken cancellationToken)
    {
        var direct = await trips.GetDatesAsync(query, cancellationToken);

        // The days a connecting journey may fill: in the range, not over yet, and without a direct trip.
        var nowUtc = clock.UtcNow;
        var today = TurkeyTime.ToLocalDate(nowUtc);
        var from = query.From ?? today;
        var withTrips = direct.Select(d => d.Date).ToHashSet();
        var open = Enumerable.Range(0, query.Days)
            .Select(offset => from.AddDays(offset))
            .Where(day => day >= today && !withTrips.Contains(day))
            .ToHashSet();
        if (open.Count == 0)
        {
            return direct;
        }

        List<ConnectingJourneyDto> journeys;
        try
        {
            journeys = await JourneysAsync(
                query.OriginCityId!.Value, query.DestinationCityId!.Value, open.Min(), open.Max(), nowUtc, cancellationToken);
        }
        catch (AppException exception) when (exception.Code == ConnectingTripErrors.SearchLimit)
        {
            // Too many trips to pair over the whole range: the days with direct trips are still right, so they are not
            // lost to it. The search of one day pairs its own trips, and says so if even those are too many.
            return direct;
        }

        var connectingDays = journeys
            .GroupBy(j => TurkeyTime.ToLocalDate(j.FirstLeg.DepartureUtc))
            .Where(day => open.Contains(day.Key))
            .Select(day => new TripDateDto(
                day.Key,
                day.Count(),
                day.Min(j => j.TotalPricePerPassenger),
                day.Max(j => Math.Min(j.FirstLeg.AvailableSeatCount, j.SecondLeg.AvailableSeatCount)),
                JourneyKind.Connecting));

        return [.. direct.Concat(connectingDays).OrderBy(d => d.Date)];
    }

    public async Task<IReadOnlyList<RouteConnectionDto>> GetConnectionsAsync(CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var direct = await PublicTrips.Bookable(db, nowUtc)
            .Select(t => new { t.OriginCityId, t.DestinationCityId })
            .Distinct()
            .ToListAsync(cancellationToken);
        var legs = await ConnectingTripLegs.Eligible(db, nowUtc)
            .Select(t => new TripTimes(t.OriginCityId, t.DestinationCityId, t.DepartureUtc, t.ArrivalUtc))
            .ToListAsync(cancellationToken);

        var directRoutes = direct.Select(p => (p.OriginCityId, p.DestinationCityId)).ToHashSet();
        var connectingRoutes = ConnectingRoutes.Find(legs, settings.Value, cancellationToken);
        connectingRoutes.ExceptWith(directRoutes);

        // At most 81 × 80 routes of each kind; grouped per origin they stay small for the client.
        var directOf = directRoutes.ToLookup(r => r.OriginCityId, r => r.DestinationCityId);
        var connectingOf = connectingRoutes.ToLookup(r => r.OriginCityId, r => r.DestinationCityId);
        return directOf.Select(origin => origin.Key)
            .Union(connectingOf.Select(origin => origin.Key))
            .Order()
            .Select(origin => new RouteConnectionDto(
                origin, [.. directOf[origin].Order()], [.. connectingOf[origin].Order()]))
            .ToList();
    }

    /// <summary>
    /// The connecting journeys whose first trip leaves between the start of <paramref name="firstDay"/> and the end of
    /// <paramref name="lastDay"/> (Turkey time): paired as the search of one day pairs them, within the same budget.
    /// </summary>
    private async Task<List<ConnectingJourneyDto>> JourneysAsync(
        int origin, int destination, DateOnly firstDay, DateOnly lastDay, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var start = TurkeyTime.DayRangeUtc(firstDay).StartUtc;
        var end = TurkeyTime.DayRangeUtc(lastDay).EndUtc;
        var eligible = ConnectingTripLegs.Eligible(db, nowUtc);

        // Only a city with a trip on to the destination can be the transfer. Asked first, it keeps the first trips few
        // over a month of days, where the search of one day reads every trip out of the origin.
        var hubs = await eligible
            .Where(t => t.DestinationCityId == destination && t.OriginCityId != origin && t.DepartureUtc > start)
            .Select(t => t.OriginCityId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (hubs.Count == 0)
        {
            return [];
        }

        var first = await ConnectingTripLegs.ReadAsync(db, eligible.Where(t => t.OriginCityId == origin
            && hubs.Contains(t.DestinationCityId) && t.DepartureUtc >= start && t.DepartureUtc < end), cancellationToken);
        if (first.Count == 0)
        {
            return [];
        }

        var options = settings.Value;
        var lo = After(first.Min(t => t.ArrivalUtc), options.MinimumTransferMinutes);
        var hi = After(first.Max(t => t.ArrivalUtc), options.MaximumTransferMinutes);
        var second = await ConnectingTripLegs.ReadAsync(db, eligible.Where(t => hubs.Contains(t.OriginCityId)
            && t.DestinationCityId == destination && t.DepartureUtc >= lo && t.DepartureUtc <= hi), cancellationToken);
        return ConnectingTripMatcher.Match(first, second, options, cancellationToken);
    }

    /// <summary>A moment some minutes later, held at <see cref="DateTime.MaxValue"/> rather than past it.</summary>
    private static DateTime After(DateTime utc, int minutes) =>
        new(Math.Min(utc.Ticks + minutes * TimeSpan.TicksPerMinute, DateTime.MaxValue.Ticks), DateTimeKind.Utc);
}
