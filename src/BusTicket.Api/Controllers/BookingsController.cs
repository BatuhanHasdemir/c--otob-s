using System.ComponentModel.DataAnnotations;
using BusTicket.Api.Auth;
using BusTicket.Application.Bookings;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// Passenger purchases (PLAN.md §6). Thin: header and body validation here, the whole purchase flow
/// in <see cref="IBookingService"/>. Responses may contain passenger names, so they are never cached.
/// </summary>
[ApiController]
[Route("api/bookings")]
[Authorize(Policy = Policies.Passenger)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class BookingsController(IBookingService bookings) : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";

    /// <summary>
    /// Buys 1–5 seats in one step: claim → pay → confirm. Send a fresh <c>Idempotency-Key</c> per purchase;
    /// repeating it with the same body returns the first result (header <c>Idempotent-Replayed: true</c>).
    /// </summary>
    [HttpPost]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Create(
        [FromHeader(Name = IdempotencyKeyHeader), Required,
         StringLength(ContractLimits.IdempotencyKeyMaxLength, MinimumLength = ContractLimits.IdempotencyKeyMinLength),
         RegularExpression("^[\\x21-\\x7E]+$", ErrorMessage = "Use visible ASCII characters only.")]
        string idempotencyKey,
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookings.PurchaseAsync(idempotencyKey, request, cancellationToken);
        if (result.Replayed)
        {
            Response.Headers[ReplayedHeader] = "true";
        }

        return CreatedAtAction(nameof(GetByPnr), new { pnr = result.Booking.Pnr }, result.Booking);
    }

    /// <summary>The caller's bookings (confirmed and failed attempts), newest first.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<BookingDto>> List(CancellationToken cancellationToken) =>
        await bookings.ListMineAsync(cancellationToken);

    /// <summary>One of the caller's bookings by PNR. Another passenger's PNR is 404.</summary>
    [HttpGet("{pnr}")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<BookingDto> GetByPnr(string pnr, CancellationToken cancellationToken) =>
        await bookings.GetByPnrAsync(pnr, cancellationToken);
}
