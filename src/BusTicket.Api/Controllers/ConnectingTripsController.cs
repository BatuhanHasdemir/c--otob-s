using System.Globalization;
using BusTicket.Application.Common.Errors;
using BusTicket.Application.Trips;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/connecting-trips")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConnectingTripsController(IConnectingTripSearchService search) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<ConnectingJourneyDto>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(422)]
    public Task<PagedResult<ConnectingJourneyDto>> Search([FromQuery] ConnectingTripSearchQuery query, CancellationToken token)
    {
        var dates = Request.Query["date"];
        if (dates.Count != 1 || Request.Query.ContainsKey("query.date") ||
            !DateOnly.TryParseExact(dates[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            query.Date != date)
            throw AppException.Validation("Use yyyy-MM-dd for the first departure date.");
        return search.SearchAsync(query, token);
    }
}
