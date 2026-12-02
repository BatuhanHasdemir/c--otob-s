using BusTicket.Api.Auth;
using BusTicket.Application.Tickets;
using BusTicket.Contracts.Bookings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// Passenger actions on one ticket (PLAN.md §5.3, §8): refund quote, cancellation, PDF. Thin: the rules live
/// in <see cref="ITicketService"/>. Another passenger's ticket is 404. Responses carry passenger data and are
/// never cached.
/// </summary>
[ApiController]
[Route("api/tickets")]
[Authorize(Policy = Policies.Passenger)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TicketsController(ITicketService tickets) : ControllerBase
{
    /// <summary>What cancelling the ticket now would refund, by the configured refund policy.</summary>
    [HttpGet("{ticketId:guid}/refund-quote")]
    [Produces("application/json")]
    [ProducesResponseType<RefundQuoteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<RefundQuoteDto> RefundQuote(Guid ticketId, CancellationToken cancellationToken) =>
        await tickets.QuoteRefundAsync(ticketId, cancellationToken);

    /// <summary>
    /// Cancels the ticket and refunds by the policy (≥ 12 h: 90 %, 2–12 h: 50 %, under 2 h: none by default).
    /// A second call is <c>409 ticket_not_active</c>; after departure <c>422 trip_departed</c>.
    /// </summary>
    [HttpPost("{ticketId:guid}/cancel")]
    [Produces("application/json")]
    [ProducesResponseType<TicketCancellationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<TicketCancellationDto> Cancel(Guid ticketId, CancellationToken cancellationToken) =>
        await tickets.CancelAsync(ticketId, cancellationToken);

    /// <summary>The ticket as a PDF with a QR code (active tickets only).</summary>
    [HttpGet("{ticketId:guid}/pdf")]
    [ProducesResponseType<Stream>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Pdf(Guid ticketId, CancellationToken cancellationToken)
    {
        var pdf = await tickets.GetPdfAsync(ticketId, cancellationToken);
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }
}
