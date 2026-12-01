using BusTicket.Api.Auth;
using BusTicket.Application.Contracts.Fleet;
using BusTicket.Application.Fleet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// Company admin: bus types and their seat templates. The company always comes from the token;
/// another company's bus type is reported as 404.
/// </summary>
[ApiController]
[Route("api/company/bus-types")]
[Authorize(Policy = Policies.CompanyAdmin)]
[Produces("application/json")]
public sealed class CompanyBusTypesController(IBusTypeService busTypes) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<BusTypeSummaryDto>> List(CancellationToken cancellationToken) =>
        await busTypes.ListAsync(cancellationToken);

    [HttpGet("{busTypeId:guid}")]
    [ProducesResponseType<BusTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<BusTypeDto> Get(Guid busTypeId, CancellationToken cancellationToken) =>
        await busTypes.GetAsync(busTypeId, cancellationToken);

    [HttpPost]
    [ProducesResponseType<BusTypeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(SaveBusTypeRequest request, CancellationToken cancellationToken)
    {
        var busType = await busTypes.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { busTypeId = busType.Id }, busType);
    }

    /// <summary>Replaces name and seat layout. Trips created earlier keep their own seat snapshot.</summary>
    [HttpPut("{busTypeId:guid}")]
    [ProducesResponseType<BusTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<BusTypeDto> Update(Guid busTypeId, SaveBusTypeRequest request, CancellationToken cancellationToken) =>
        await busTypes.UpdateAsync(busTypeId, request, cancellationToken);

    [HttpDelete("{busTypeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid busTypeId, CancellationToken cancellationToken)
    {
        await busTypes.DeleteAsync(busTypeId, cancellationToken);
        return NoContent();
    }
}

/// <summary>Company admin: buses. The company always comes from the token; another company's bus is reported as 404.</summary>
[ApiController]
[Route("api/company/buses")]
[Authorize(Policy = Policies.CompanyAdmin)]
[Produces("application/json")]
public sealed class CompanyBusesController(IBusService buses) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<BusDto>> List(CancellationToken cancellationToken) =>
        await buses.ListAsync(cancellationToken);

    [HttpGet("{busId:guid}")]
    [ProducesResponseType<BusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<BusDto> Get(Guid busId, CancellationToken cancellationToken) =>
        await buses.GetAsync(busId, cancellationToken);

    [HttpPost]
    [ProducesResponseType<BusDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CreateBusRequest request, CancellationToken cancellationToken)
    {
        var bus = await buses.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { busId = bus.Id }, bus);
    }

    [HttpPut("{busId:guid}")]
    [ProducesResponseType<BusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<BusDto> Update(Guid busId, UpdateBusRequest request, CancellationToken cancellationToken) =>
        await buses.UpdateAsync(busId, request, cancellationToken);

    [HttpDelete("{busId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid busId, CancellationToken cancellationToken)
    {
        await buses.DeleteAsync(busId, cancellationToken);
        return NoContent();
    }
}
