namespace BusTicket.Domain.Audit;

/// <summary>
/// One append-only audit record (PLAN.md §9). Data changes are written in the same <c>SaveChanges</c> as the
/// change they describe; security events are written by the service that detects them. Records are never
/// updated or deleted. They carry no personal data: people are referred to by id only.
/// </summary>
public sealed class AuditLog
{
    public const int ActionMaxLength = 40;
    public const int EntityNameMaxLength = 40;
    public const int EntityIdMaxLength = 40;

    /// <summary>Long enough for any textual IPv6 address.</summary>
    public const int IpAddressMaxLength = 45;

    private AuditLog()
    {
        // Used by EF Core.
    }

    /// <summary>Database-generated and increasing, so it also orders records written in the same instant.</summary>
    public long Id { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    /// <summary>Who acted. Null for background jobs (no request) and for anonymous requests.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>
    /// The company whose data the record is about, not the actor's company: a passenger's purchase is
    /// recorded under the trip's company. Null for data that belongs to no company (passenger accounts).
    /// </summary>
    public Guid? CompanyId { get; private set; }

    /// <summary><c>Created</c>, <c>Updated</c>, <c>Deleted</c> or a security event name (see <c>Contracts.Audit.AuditNames</c>).</summary>
    public string Action { get; private set; } = string.Empty;

    public string EntityName { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    /// <summary>
    /// Changed properties as JSON: <c>{"Status":{"old":"Scheduled","new":"Cancelled"}}</c>. A creation has only
    /// <c>new</c> values, a deletion only <c>old</c> ones, a security event an empty object.
    /// </summary>
    public string ChangesJson { get; private set; } = "{}";

    /// <summary>The caller's address; null outside a request.</summary>
    public string? IpAddress { get; private set; }

    public static AuditLog Record(
        DateTime occurredAtUtc,
        Guid? userId,
        Guid? companyId,
        string action,
        string entityName,
        string entityId,
        string changesJson,
        string? ipAddress)
    {
        if (occurredAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Audit time must be UTC.", nameof(occurredAtUtc));
        }

        return new AuditLog
        {
            OccurredAtUtc = occurredAtUtc,
            UserId = userId,
            CompanyId = companyId,
            Action = Require(action, ActionMaxLength, nameof(action)),
            EntityName = Require(entityName, EntityNameMaxLength, nameof(entityName)),
            EntityId = Require(entityId, EntityIdMaxLength, nameof(entityId)),
            ChangesJson = string.IsNullOrWhiteSpace(changesJson)
                ? throw new ArgumentException("Changes are required; use \"{}\" for none.", nameof(changesJson))
                : changesJson,
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress[..Math.Min(ipAddress.Length, IpAddressMaxLength)],
        };
    }

    private static string Require(string value, int maxLength, string parameterName) =>
        string.IsNullOrWhiteSpace(value) || value.Length > maxLength
            ? throw new ArgumentException($"A value of 1-{maxLength} characters is required.", parameterName)
            : value;
}
