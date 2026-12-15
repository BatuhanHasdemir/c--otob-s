using BusTicket.Api.Auth;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Application.Trips;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>Turkey's 81 provinces (reference data, public).</summary>
[ApiController]
[Route("api/cities")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class CitiesController(ICityService cities) : ControllerBase
{
    [HttpGet]
    [ResponseCache(Duration = 86_400)]
    public async Task<IReadOnlyList<CityDto>> List(CancellationToken cancellationToken) =>
        await cities.ListAsync(cancellationToken);
}

/// <summary>Public trip search and seat map (PLAN.md §5.6). No sign-in needed; no personal data.</summary>
[ApiController]
[Route("api/trips")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class TripsController(
    ITripSearchService search, IJourneySearchService journeys, ITripHighlightsService highlights) : ControllerBase
{
    /// <summary>Scheduled, not yet departed trips of active companies on a Europe/Istanbul day, earliest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<TripSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<TripSummaryDto>> Search([FromQuery] TripSearchQuery query, CancellationToken cancellationToken) =>
        await search.SearchAsync(query, cancellationToken);

    /// <summary>
    /// The Europe/Istanbul days on which <c>GET /api/journeys</c> lists something for the route: each day with direct
    /// trips, with their number, the lowest fare and the free seats, and (phase 20) each day without one that has
    /// connecting journeys, with <c>kind</c> <c>Connecting</c>. <c>from</c> defaults to today, <c>days</c> to 30 (at
    /// most 60).
    /// </summary>
    [HttpGet("dates")]
    [ProducesResponseType<IReadOnlyList<TripDateDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IReadOnlyList<TripDateDto>> Dates([FromQuery] TripDateQuery query, CancellationToken cancellationToken) =>
        await journeys.GetDatesAsync(query, cancellationToken);

    /// <summary>
    /// Every origin with bookable trips, the destinations they go to on any future day however full, and (phase 20) the
    /// cities they reach only with one transfer: what the search can find. The search box offers only these cities.
    /// </summary>
    [HttpGet("connections")]
    [ProducesResponseType<IReadOnlyList<RouteConnectionDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<RouteConnectionDto>> Connections(CancellationToken cancellationToken) =>
        await journeys.GetConnectionsAsync(cancellationToken);

    /// <summary>
    /// Where the origin's trips go this week (today in Turkey and the six days after it): every destination with a
    /// bookable trip that still has a free seat, with the lowest fare, its undiscounted price if any and the number of
    /// discounted trips. Cheapest first.
    /// </summary>
    [HttpGet("routes")]
    [ProducesResponseType<TripWeekDto<RouteOfferDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<TripWeekDto<RouteOfferDto>> Routes([FromQuery] WeekRoutesQuery query, CancellationToken cancellationToken) =>
        await search.GetWeekRoutesAsync(query, cancellationToken);

    /// <summary>
    /// The route's price list for the same week: one row per company with its trips that still have a free seat and the
    /// cheapest of them. Cheapest first.
    /// </summary>
    [HttpGet("offers")]
    [ProducesResponseType<TripWeekDto<CompanyOfferDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<TripWeekDto<CompanyOfferDto>> Offers([FromQuery] WeekOffersQuery query, CancellationToken cancellationToken) =>
        await search.GetWeekOffersAsync(query, cancellationToken);

    /// <summary>
    /// What is on sale, summed up for the home page (phase 15): counts, the best discounted trips per company and route,
    /// the routes with the most trips, the busiest origins, the companies and every destination's cheapest trip. Only
    /// bookable trips with a free seat count, on any future day.
    /// </summary>
    [HttpGet("highlights")]
    [ProducesResponseType<TripHighlightsDto>(StatusCodes.Status200OK)]
    public async Task<TripHighlightsDto> Highlights(CancellationToken cancellationToken) =>
        await highlights.GetAsync(cancellationToken);

    [HttpGet("{tripId:guid}/seats")]
    [ProducesResponseType<SeatMapDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<SeatMapDto> Seats(Guid tripId, CancellationToken cancellationToken) =>
        await search.GetSeatMapAsync(tripId, cancellationToken);
}

/// <summary>
/// Company admin: trips of the caller's company. A trip can be changed or deleted only before any
/// seat is taken; afterwards it can only be cancelled, which refunds every active ticket in full.
/// </summary>
[ApiController]
[Route("api/company/trips")]
[Authorize(Policy = Policies.CompanyAdmin)]
[Produces("application/json")]
public sealed class CompanyTripsController(ITripService trips, ITripCancellationService cancellations) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<CompanyTripDto>> List([FromQuery] CompanyTripQuery query, CancellationToken cancellationToken) =>
        await trips.ListAsync(query, cancellationToken);

    [HttpGet("{tripId:guid}")]
    [ProducesResponseType<CompanyTripDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<CompanyTripDto> Get(Guid tripId, CancellationToken cancellationToken) =>
        await trips.GetAsync(tripId, cancellationToken);

    [HttpPost]
    [ProducesResponseType<CompanyTripDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(SaveTripRequest request, CancellationToken cancellationToken)
    {
        var trip = await trips.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { tripId = trip.Id }, trip);
    }

    /// <summary>All or nothing: a conflict on any date creates no trip and lists the conflicting dates.</summary>
    [HttpPost("bulk")]
    [ProducesResponseType<BulkCreateTripsResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateBulk(CreateTripsBulkRequest request, CancellationToken cancellationToken)
    {
        var result = await trips.CreateBulkAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{tripId:guid}")]
    [ProducesResponseType<CompanyTripDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<CompanyTripDto> Update(Guid tripId, SaveTripRequest request, CancellationToken cancellationToken) =>
        await trips.UpdateAsync(tripId, request, cancellationToken);

    [HttpDelete("{tripId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid tripId, CancellationToken cancellationToken)
    {
        await trips.DeleteAsync(tripId, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Cancels the trip (PLAN.md §5.4): every active ticket becomes <c>CancelledByCompany</c> with a 100 % refund.
    /// Already cancelled: <c>409 trip_already_cancelled</c>; departed: <c>422 trip_departed</c>.
    /// </summary>
    [HttpPost("{tripId:guid}/cancel")]
    [ProducesResponseType<TripCancellationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<TripCancellationDto> Cancel(Guid tripId, CancellationToken cancellationToken) =>
        await cancellations.CancelAsync(tripId, cancellationToken);
}
