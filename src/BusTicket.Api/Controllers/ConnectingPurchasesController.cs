using System.ComponentModel.DataAnnotations;
using BusTicket.Api.Auth;
using BusTicket.Application.Bookings;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

[ApiController]
[Route("api/connecting-purchases")]
[Authorize(Policy = Policies.Passenger)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConnectingPurchasesController(ConnectingPurchaseService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromHeader(Name = BookingsController.IdempotencyKeyHeader), Required,
         StringLength(ContractLimits.IdempotencyKeyMaxLength, MinimumLength = ContractLimits.IdempotencyKeyMinLength),
         RegularExpression("^[!-~]+$")] string key, CreateConnectingPurchaseRequest request, CancellationToken ct)
    {
        var (purchase, replayed) = await service.CreateAsync(key, request, ct);
        var route = new { id = purchase.PurchaseId };
        if (purchase.State != "Confirmed")
            return AcceptedAtAction(nameof(Get), route, purchase);
        if (!replayed)
            return CreatedAtAction(nameof(Get), route, purchase);
        Response.Headers[BookingsController.ReplayedHeader] = "true";
        return Ok(purchase);
    }

    [HttpGet("{id:guid}")]
    public Task<ConnectingPurchaseDto> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpGet("by-key")]
    public Task<ConnectingPurchaseDto> ByKey(
        [FromHeader(Name = BookingsController.IdempotencyKeyHeader), Required,
         StringLength(ContractLimits.IdempotencyKeyMaxLength, MinimumLength = ContractLimits.IdempotencyKeyMinLength),
         RegularExpression("^[!-~]+$")] string key, CancellationToken ct) => service.ByKeyAsync(key, ct);

    [HttpGet]
    public Task<List<ConnectingPurchaseSummary>> List(CancellationToken ct) => service.ListAsync(ct);
}
