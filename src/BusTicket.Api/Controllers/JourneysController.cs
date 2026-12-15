using BusTicket.Application.Trips;
using BusTicket.Contracts.Trips;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// The passenger's search (phase 20): a route's direct trips on a day, or its connecting journeys when it has none that
/// day. No sign-in needed; no personal data.
/// </summary>
[ApiController]
[Route("api/journeys")]
[AllowAnonymous]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class JourneysController(IJourneySearchService journeys) : ControllerBase
{
    /// <summary>
    /// The Europe/Istanbul day's direct trips, earliest first, full ones included (<c>kind</c> <c>Direct</c>). When the
    /// route has none that day, journeys of two trips with one transfer instead (<c>kind</c> <c>Connecting</c>), earliest
    /// arrival first. Only that list is paged and filled.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<JourneySearchResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<JourneySearchResultDto> Search([FromQuery] TripSearchQuery query, CancellationToken cancellationToken) =>
        await journeys.SearchAsync(query, cancellationToken);
}
