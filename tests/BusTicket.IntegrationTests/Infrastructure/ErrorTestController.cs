using System.ComponentModel.DataAnnotations;
using BusTicket.Application.Common.Errors;
using BusTicket.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>Test-only endpoints that throw each exception category the global handler must map.</summary>
[ApiController]
[AllowAnonymous]
[Route("test/errors")]
public sealed class ErrorTestController : ControllerBase
{
    [HttpGet("app-conflict")]
    public IActionResult AppConflict() =>
        throw AppException.Conflict(
            "bus_schedule_conflict",
            "Bus is already scheduled.",
            new Dictionary<string, object?> { ["conflictingDates"] = new[] { "2026-12-24", "2026-12-25" } });

    [HttpGet("app-not-found")]
    public IActionResult AppNotFound() => throw AppException.NotFound();

    [HttpGet("domain")]
    public IActionResult Domain() => throw new DomainException("gender_rule_violation", "Adjacent seat rule violated.");

    [HttpGet("concurrency")]
    public IActionResult Concurrency() => throw new DbUpdateConcurrencyException("Row version changed.");

    [HttpGet("database-busy")]
    public IActionResult DatabaseBusy() =>
        throw new DbUpdateException("Save failed.", new SqliteException("database is locked", 5));

    [HttpGet("unique-violation")]
    public IActionResult UniqueViolation() =>
        throw new DbUpdateException("Save failed.", new SqliteException("UNIQUE constraint failed: Companies.NormalizedName", 19, 2067));

    [HttpGet("unhandled")]
    public IActionResult Unhandled() => throw new InvalidOperationException("secret internal detail");

    [HttpPost("validate")]
    public IActionResult Validate(ValidateRequest request) => Ok(request);

    // On positional records, validation attributes go on the constructor parameter (no "property:" target).
    public sealed record ValidateRequest([Required, StringLength(100, MinimumLength = 2)] string? FullName);
}
