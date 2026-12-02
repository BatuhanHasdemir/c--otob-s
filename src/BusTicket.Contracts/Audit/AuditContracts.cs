using System.ComponentModel.DataAnnotations;
using BusTicket.Contracts.Common;

namespace BusTicket.Contracts.Audit;

/// <summary>
/// Entity, action and synthetic property names of the audit log. The server stores exactly these values,
/// and clients map them to display text, so they never change.
/// </summary>
public static class AuditNames
{
    public const string Company = "Company";
    public const string BusType = "BusType";
    public const string Bus = "Bus";
    public const string Trip = "Trip";
    public const string Booking = "Booking";
    public const string Ticket = "Ticket";
    public const string Refund = "Refund";
    public const string User = "User";

    public static IReadOnlyList<string> Entities { get; } = [Company, BusType, Bus, Trip, Booking, Ticket, Refund, User];

    public const string Created = "Created";
    public const string Updated = "Updated";
    public const string Deleted = "Deleted";
    public const string RefreshTokenReuseDetected = "RefreshTokenReuseDetected";
    public const string AccountLockedOut = "AccountLockedOut";

    /// <summary>Synthetic properties: a bus type's seat template is recorded on the bus type, a user's role on the user.</summary>
    public const string SeatCountProperty = "SeatCount";
    public const string SeatLayoutProperty = "SeatLayout";
    public const string RoleProperty = "Role";
}

/// <summary>
/// Query of <c>GET /api/company/audit-logs</c>. Dates are Europe/Istanbul calendar days, both inclusive.
/// Newest records first.
/// </summary>
public class AuditLogQuery : IValidatableObject
{
    public DateOnly? DateFrom { get; init; }

    public DateOnly? DateTo { get; init; }

    /// <summary>One of <see cref="AuditNames.Entities"/>.</summary>
    [MaxLength(40)]
    public string? Entity { get; init; }

    /// <summary>The history of one record, e.g. a trip id.</summary>
    [MaxLength(40)]
    public string? EntityId { get; init; }

    [Range(1, 10_000)]
    public int Page { get; init; } = 1;

    [Range(1, ContractLimits.AuditLogMaxPageSize)]
    public int Size { get; init; } = 50;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DateFrom is { } from && DateTo is { } to && from > to)
        {
            yield return new ValidationResult("DateFrom must not be after DateTo.", [nameof(DateTo)]);
        }

        if (Entity is not null && !AuditNames.Entities.Contains(Entity, StringComparer.Ordinal))
        {
            yield return new ValidationResult(
                $"Entity must be one of: {string.Join(", ", AuditNames.Entities)}.", [nameof(Entity)]);
        }
    }
}

/// <summary>Query of <c>GET /api/admin/audit-logs</c>: every company, optionally one.</summary>
public sealed class AdminAuditLogQuery : AuditLogQuery
{
    public Guid? CompanyId { get; init; }
}

public enum AuditActorKindDto
{
    /// <summary>A background job (no request).</summary>
    System,

    /// <summary>A request without a signed-in user, e.g. registration or a refresh token call.</summary>
    Anonymous,
    Passenger,
    CompanyAdmin,
    PlatformAdmin,

    /// <summary>The user no longer exists or has no role.</summary>
    Unknown,
}

/// <summary>
/// Who acted. Resolved from the user table when the list is read, never stored in the record. <c>UserId</c>
/// and <c>Email</c> are shown only where the viewer may know the person: a platform admin sees ids of everyone
/// and emails of admins; a company admin sees only the admins of their own company.
/// </summary>
public sealed record AuditActorDto(AuditActorKindDto Kind, Guid? UserId, string? Email);

/// <summary>One changed property. Values are invariant text (decimal point, ISO 8601 UTC times, enum names).</summary>
public sealed record AuditChangeDto(string Property, string? OldValue, string? NewValue);

/// <summary>
/// One audit record. <c>EntityLabel</c> is a readable name of the record looked up when the list is read
/// (company or bus type name, plate, route, PNR, admin email); null when it no longer exists or is not shown.
/// <c>EntityTimeUtc</c> is a trip's departure. <c>IpAddress</c> is shown to platform admins only.
/// </summary>
public sealed record AuditLogDto(
    long Id,
    DateTime OccurredAtUtc,
    string Action,
    string Entity,
    string EntityId,
    string? EntityLabel,
    DateTime? EntityTimeUtc,
    Guid? CompanyId,
    string? CompanyName,
    AuditActorDto Actor,
    string? IpAddress,
    IReadOnlyList<AuditChangeDto> Changes);
