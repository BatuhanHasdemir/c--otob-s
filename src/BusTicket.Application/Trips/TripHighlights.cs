using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;

namespace BusTicket.Application.Trips;

/// <summary>A trip on sale as the highlights see it: one row per trip, before any grouping.</summary>
public sealed record HighlightTrip(
    Guid CompanyId,
    string CompanyName,
    int OriginCityId,
    string OriginCityName,
    int DestinationCityId,
    string DestinationCityName,
    DateTime DepartureUtc,
    decimal Price,
    decimal? ListPrice);

/// <summary>
/// Turns the trips on sale into the home page's highlights (phase 15). Pure: <see cref="TripHighlightsService"/> loads
/// the rows and this decides what they show, so the rules are tested apart from the database. Every tie is broken down
/// to ids, so the same trips always give the same answer.
/// </summary>
public static class TripHighlights
{
    public static TripHighlightsDto Build(IReadOnlyCollection<HighlightTrip> trips)
    {
        ArgumentNullException.ThrowIfNull(trips);

        return new TripHighlightsDto(
            Stats(trips),
            Deals(trips),
            PopularRoutes(trips),
            BusiestCities(trips),
            Companies(trips),
            Destinations(trips));
    }

    private static TripHighlightStatsDto Stats(IReadOnlyCollection<HighlightTrip> trips) => new(
        trips.Select(t => t.CompanyId).Distinct().Count(),
        trips.Select(t => t.OriginCityId).Concat(trips.Select(t => t.DestinationCityId)).Distinct().Count(),
        trips.Select(t => (t.OriginCityId, t.DestinationCityId)).Distinct().Count(),
        trips.Count,
        trips.Count(IsDiscounted));

    /// <summary>
    /// One deal per company and route, from its discounted trips. The saving is compared as a share of the undiscounted
    /// price, so ₺60 off ₺300 (20 %) comes before ₺100 off ₺1.000 (10 %).
    /// </summary>
    private static List<TripDealDto> Deals(IEnumerable<HighlightTrip> trips) =>
        trips
            .Where(IsDiscounted)
            .GroupBy(t => (t.CompanyId, t.OriginCityId, t.DestinationCityId))
            .Select(deal =>
            {
                var best = deal
                    .OrderByDescending(Saving)
                    .ThenBy(t => t.Price)
                    .ThenBy(t => t.DepartureUtc)
                    .First();
                return (Saving: Saving(best), Deal: new TripDealDto(
                    best.CompanyName,
                    best.OriginCityId,
                    best.OriginCityName,
                    best.DestinationCityId,
                    best.DestinationCityName,
                    best.Price,
                    best.ListPrice!.Value,
                    deal.Count(),
                    Day(best.DepartureUtc),
                    deal.Max(t => Day(t.DepartureUtc))));
            })
            .OrderByDescending(d => d.Saving)
            .ThenBy(d => d.Deal.Price)
            .ThenBy(d => d.Deal.Date)
            .ThenBy(d => d.Deal.CompanyName, StringComparer.Ordinal)
            .ThenBy(d => d.Deal.OriginCityId)
            .ThenBy(d => d.Deal.DestinationCityId)
            .Take(ContractLimits.HighlightDeals)
            .Select(d => d.Deal)
            .ToList();

    /// <summary>
    /// The routes with the most trips. Many routes run once a day, so of equal counts the route between busier cities
    /// (more trips leaving and arriving at both ends) comes first, then the cheaper one.
    /// </summary>
    private static List<PopularRouteDto> PopularRoutes(IReadOnlyCollection<HighlightTrip> trips)
    {
        var traffic = trips
            .SelectMany(t => new[] { t.OriginCityId, t.DestinationCityId })
            .GroupBy(city => city)
            .ToDictionary(city => city.Key, city => city.Count());

        return trips
            .GroupBy(t => (t.OriginCityId, t.DestinationCityId))
            .Select(route =>
            {
                var cheapest = Cheapest(route);
                return (Busy: traffic[route.Key.OriginCityId] + traffic[route.Key.DestinationCityId], Route: new PopularRouteDto(
                    cheapest.OriginCityId,
                    cheapest.OriginCityName,
                    cheapest.DestinationCityId,
                    cheapest.DestinationCityName,
                    route.Count(),
                    route.Select(t => t.CompanyId).Distinct().Count(),
                    cheapest.Price,
                    cheapest.ListPrice,
                    Day(cheapest.DepartureUtc)));
            })
            .OrderByDescending(r => r.Route.TripCount)
            .ThenByDescending(r => r.Busy)
            .ThenBy(r => r.Route.LowestPrice)
            .ThenBy(r => r.Route.OriginCityId)
            .ThenBy(r => r.Route.DestinationCityId)
            .Take(ContractLimits.HighlightPopularRoutes)
            .Select(r => r.Route)
            .ToList();
    }

    private static List<BusyCityDto> BusiestCities(IEnumerable<HighlightTrip> trips) =>
        trips
            .GroupBy(t => (t.OriginCityId, t.OriginCityName))
            .Select(city => new BusyCityDto(
                city.Key.OriginCityId,
                city.Key.OriginCityName,
                city.Count(),
                city.Select(t => t.DestinationCityId).Distinct().Count()))
            .OrderByDescending(c => c.TripCount)
            .ThenByDescending(c => c.DestinationCount)
            .ThenBy(c => c.CityId)
            .Take(ContractLimits.HighlightBusiestCities)
            .ToList();

    private static List<CompanyHighlightDto> Companies(IEnumerable<HighlightTrip> trips) =>
        trips
            .GroupBy(t => (t.CompanyId, t.CompanyName))
            .Select(company => new CompanyHighlightDto(
                company.Key.CompanyName,
                company.Count(),
                company.Select(t => (t.OriginCityId, t.DestinationCityId)).Distinct().Count(),
                company.SelectMany(t => new[] { t.OriginCityId, t.DestinationCityId }).Distinct().Count(),
                company.Min(t => t.Price)))
            .OrderByDescending(c => c.TripCount)
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .Take(ContractLimits.HighlightCompanies)
            .ToList();

    private static List<DestinationHighlightDto> Destinations(IEnumerable<HighlightTrip> trips) =>
        trips
            .GroupBy(t => t.DestinationCityId)
            .Select(city =>
            {
                var cheapest = Cheapest(city);
                return new DestinationHighlightDto(
                    city.Key,
                    cheapest.DestinationCityName,
                    city.Select(t => t.OriginCityId).Distinct().Count(),
                    cheapest.Price,
                    cheapest.ListPrice,
                    cheapest.OriginCityId,
                    cheapest.OriginCityName,
                    Day(cheapest.DepartureUtc));
            })
            .OrderBy(d => d.CityId)
            .ToList();

    /// <summary>The trip a row's lowest fare comes from: the cheapest, then the earliest, then by origin and company.</summary>
    private static HighlightTrip Cheapest(IEnumerable<HighlightTrip> trips) =>
        trips
            .OrderBy(t => t.Price)
            .ThenBy(t => t.DepartureUtc)
            .ThenBy(t => t.OriginCityId)
            .ThenBy(t => t.CompanyName, StringComparer.Ordinal)
            .First();

    private static bool IsDiscounted(HighlightTrip trip) => trip.ListPrice is { } list && list > trip.Price;

    /// <summary>The saving as a share of the undiscounted price (0 when the trip is not discounted).</summary>
    private static decimal Saving(HighlightTrip trip) =>
        IsDiscounted(trip) ? (trip.ListPrice!.Value - trip.Price) / trip.ListPrice.Value : 0m;

    private static DateOnly Day(DateTime utc) => TurkeyTime.ToLocalDate(utc);
}
