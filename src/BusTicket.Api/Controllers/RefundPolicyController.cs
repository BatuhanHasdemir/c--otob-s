using BusTicket.Application.Tickets;
using BusTicket.Contracts.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// The refund schedule (PLAN.md §5.3), public so the home page's questions can quote it (phase 15). It comes from
/// configuration; what a given ticket would get back is still the passenger's refund quote.
/// </summary>
[ApiController]
[Route("api/refund-policy")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class RefundPolicyController(IRefundPolicyService policy) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<RefundPolicyDto>(StatusCodes.Status200OK)]
    public RefundPolicyDto Get() => policy.Get();
}
