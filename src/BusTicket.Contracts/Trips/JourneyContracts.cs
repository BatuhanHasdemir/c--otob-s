using BusTicket.Contracts.Common;

namespace BusTicket.Contracts.Trips;

/// <summary>How a day's results reach the destination (phase 20).</summary>
public enum JourneyKind
{
    /// <summary>The route has at least one direct trip that day, full or not: only the direct trips are listed.</summary>
    Direct,

    /// <summary>
    /// The route has no direct trip that day: journeys of two trips with one transfer are listed instead, the first trip
    /// ending in the city where the second starts.
    /// </summary>
    Connecting,
}

/// <summary>
/// Answer of <c>GET /api/journeys</c> (phase 20): a day's direct trips or, when the route has none that day, its
/// connecting journeys. Only the list that <see cref="Kind"/> names is filled and paged; the other one is empty.
/// </summary>
public sealed record JourneySearchResultDto(
    JourneyKind Kind,
    PagedResult<TripSummaryDto> Trips,
    PagedResult<ConnectingJourneyDto> Connections);
