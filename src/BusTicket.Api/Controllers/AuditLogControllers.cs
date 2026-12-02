using BusTicket.Api.Auth;
using BusTicket.Application.Audit;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.Api.Controllers;

/// <summary>
/// The company admin's view of the audit log (PLAN.md §9): only records about the caller's own company,
/// newest first. Read-only: audit records cannot be changed or deleted.
/// </summary>
[ApiController]
[Route("api/company/audit-logs")]
[Authorize(Policy = Policies.CompanyAdmin)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyAuditLogsController(IAuditLogService auditLogs) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<AuditLogDto>> List([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        await auditLogs.ListForCompanyAsync(query, cancellationToken);
}

/// <summary>The platform admin's view of the audit log: every company, optionally filtered to one.</summary>
[ApiController]
[Route("api/admin/audit-logs")]
[Authorize(Policy = Policies.PlatformAdmin)]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAuditLogsController(IAuditLogService auditLogs) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<PagedResult<AuditLogDto>> List([FromQuery] AdminAuditLogQuery query, CancellationToken cancellationToken) =>
        await auditLogs.ListAllAsync(query, cancellationToken);
}
