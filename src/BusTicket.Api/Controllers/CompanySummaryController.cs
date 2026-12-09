using BusTicket.Api.Auth;
using BusTicket.Application.Companies;
using BusTicket.Contracts.Companies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// The first screen of the company panel: this week's trips, the last seven days' sales and refunds, today's and
/// tomorrow's departures and what needs attention. Only the caller's own company, decided from the token.
/// </summary>
[ApiController]
[Route("api/company/summary")]
[Authorize(Policy = Policies.CompanyAdmin)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanySummaryController(ICompanySummaryService summaries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<CompanySummaryDto>(StatusCodes.Status200OK)]
    public async Task<CompanySummaryDto> Get(CancellationToken cancellationToken) =>
        await summaries.GetAsync(cancellationToken);
}
