using BusTicket.Api.Auth;
using BusTicket.Application.Companies;
using BusTicket.Application.Contracts.Companies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>Platform admin: companies and company admin accounts. Companies are never deleted, only deactivated.</summary>
[ApiController]
[Route("api/admin/companies")]
[Authorize(Policy = Policies.PlatformAdmin)]
[Produces("application/json")]
public sealed class AdminCompaniesController(ICompanyService companies) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<CompanyDto>> List(CancellationToken cancellationToken) =>
        await companies.ListAsync(cancellationToken);

    [HttpGet("{companyId:guid}")]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<CompanyDto> Get(Guid companyId, CancellationToken cancellationToken) =>
        await companies.GetAsync(companyId, cancellationToken);

    [HttpPost]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCompanyRequest request, CancellationToken cancellationToken)
    {
        var company = await companies.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { companyId = company.Id }, company);
    }

    /// <summary>Renames and/or (de)activates. Deactivation closes the company and ends its admins' sessions.</summary>
    [HttpPut("{companyId:guid}")]
    [ProducesResponseType<CompanyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<CompanyDto> Update(Guid companyId, UpdateCompanyRequest request, CancellationToken cancellationToken) =>
        await companies.UpdateAsync(companyId, request, cancellationToken);

    [HttpGet("{companyId:guid}/admins")]
    [ProducesResponseType<IReadOnlyList<CompanyAdminDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IReadOnlyList<CompanyAdminDto>> ListAdmins(Guid companyId, CancellationToken cancellationToken) =>
        await companies.ListAdminsAsync(companyId, cancellationToken);

    [HttpPost("{companyId:guid}/admins")]
    [ProducesResponseType<CompanyAdminDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAdmin(
        Guid companyId, CreateCompanyAdminRequest request, CancellationToken cancellationToken)
    {
        var admin = await companies.CreateAdminAsync(companyId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, admin);
    }

    /// <summary>Deactivates the admin and ends all of their sessions.</summary>
    [HttpPost("{companyId:guid}/admins/{userId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateAdmin(Guid companyId, Guid userId, CancellationToken cancellationToken)
    {
        await companies.SetAdminActiveAsync(companyId, userId, isActive: false, cancellationToken);
        return NoContent();
    }

    [HttpPost("{companyId:guid}/admins/{userId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateAdmin(Guid companyId, Guid userId, CancellationToken cancellationToken)
    {
        await companies.SetAdminActiveAsync(companyId, userId, isActive: true, cancellationToken);
        return NoContent();
    }
}
