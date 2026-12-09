namespace BusTicket.Contracts.Trips;

/// <summary>
/// Answer of <c>GET /api/trips/highlights</c> (phase 15): what is on sale, summed up for the home page's sections below
/// the search. Every part is computed from the same set of trips: bookable (scheduled, not yet departed, of an active
/// company) and with at least one free seat, on any future day. Lists are capped (see <c>ContractLimits</c>).
/// </summary>
public sealed record TripHighlightsDto(
    TripHighlightStatsDto Stats,
    IReadOnlyList<TripDealDto> Deals,
    IReadOnlyList<PopularRouteDto> PopularRoutes,
    IReadOnlyList<BusyCityDto> BusiestCities,
    IReadOnlyList<CompanyHighlightDto> Companies,
    IReadOnlyList<DestinationHighlightDto> Destinations);

/// <summary>Counts over the trips on sale: companies, cities (origins and destinations), routes, trips, discounted trips.</summary>
public sealed record TripHighlightStatsDto(int CompanyCount, int CityCount, int RouteCount, int TripCount, int DiscountedTripCount);

/// <summary>
/// A company's discounted trips on one route. <c>Price</c> and <c>ListPrice</c> are those of its best deal (the largest
/// saving as a share of the undiscounted price; of equal savings the cheapest, then the earliest), <c>Date</c> is that
/// trip's Europe/Istanbul day and <c>LastDate</c> the day of the last discounted trip on sale. Best saving first.
/// </summary>
public sealed record TripDealDto(
    string CompanyName,
    int OriginCityId,
    string OriginCityName,
    int DestinationCityId,
    string DestinationCityName,
    decimal Price,
    decimal ListPrice,
    int TripCount,
    DateOnly Date,
    DateOnly LastDate);

/// <summary>
/// A route with many trips: how many, by how many companies, and its cheapest trip (fare, undiscounted price if any and
/// Europe/Istanbul day). Most trips first; of equal counts, the route between busier cities first.
/// </summary>
public sealed record PopularRouteDto(
    int OriginCityId,
    string OriginCityName,
    int DestinationCityId,
    string DestinationCityName,
    int TripCount,
    int CompanyCount,
    decimal LowestPrice,
    decimal? ListPrice,
    DateOnly LowestPriceDate);

/// <summary>A city trips leave from: how many trips and to how many destinations. Most trips first.</summary>
public sealed record BusyCityDto(int CityId, string CityName, int TripCount, int DestinationCount);

/// <summary>
/// A company selling trips: how many, on how many routes, between how many cities, and its lowest fare. Most trips
/// first.
/// </summary>
public sealed record CompanyHighlightDto(string Name, int TripCount, int RouteCount, int CityCount, decimal LowestPrice);

/// <summary>
/// A city trips go to: from how many origins, and its cheapest trip (fare, undiscounted price if any, origin and
/// Europe/Istanbul day). Ordered by city id.
/// </summary>
public sealed record DestinationHighlightDto(
    int CityId,
    string CityName,
    int OriginCount,
    decimal LowestPrice,
    decimal? ListPrice,
    int LowestPriceOriginCityId,
    string LowestPriceOriginCityName,
    DateOnly LowestPriceDate);
