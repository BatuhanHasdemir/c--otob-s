using System.Text.Json;
using BusTicket.Application.Auth;
using BusTicket.Contracts.Audit;
using BusTicket.Domain.Fleet;

namespace BusTicket.Application.Audit;

/// <summary>
/// Who is reading the audit log: a platform admin (no company) or the admin of one company. Decides which
/// people may be named; the stored records never contain personal data, so this only governs live lookups.
/// </summary>
public sealed record AuditViewer(Guid? CompanyId)
{
    public static AuditViewer Platform { get; } = new((Guid?)null);

    public bool IsPlatform => CompanyId is null;

    /// <summary>
    /// A platform admin may know every admin; a company admin only the admins of their own company.
    /// Passengers are never named to anyone in the audit log.
    /// </summary>
    public bool MayName(AuthUser user) => user.Role switch
    {
        Roles.CompanyAdmin => IsPlatform || user.CompanyId == CompanyId,
        Roles.PlatformAdmin => IsPlatform,
        _ => false,
    };
}

/// <summary>Pure mapping of stored audit data to the contract (unit tested).</summary>
public static class AuditLogMapping
{
    /// <summary>
    /// The actor of a record. No user: a background job when there was no request either (no address),
    /// otherwise an anonymous request. Ids are shown to the platform admin and to whoever may name the user.
    /// </summary>
    public static AuditActorDto Actor(Guid? userId, string? ipAddress, AuthUser? user, AuditViewer viewer)
    {
        if (userId is null)
        {
            return new AuditActorDto(ipAddress is null ? AuditActorKindDto.System : AuditActorKindDto.Anonymous, null, null);
        }

        var kind = user?.Role switch
        {
            Roles.Passenger => AuditActorKindDto.Passenger,
            Roles.CompanyAdmin => AuditActorKindDto.CompanyAdmin,
            Roles.PlatformAdmin => AuditActorKindDto.PlatformAdmin,
            _ => AuditActorKindDto.Unknown,
        };

        var mayName = user is not null && viewer.MayName(user);
        return new AuditActorDto(
            kind,
            viewer.IsPlatform || mayName ? userId : null,
            mayName ? user!.Email : null);
    }

    /// <summary>Reads <c>{"Prop":{"old":..,"new":..}}</c> into invariant text values, in stored order.</summary>
    public static IReadOnlyList<AuditChangeDto> ParseChanges(string changesJson)
    {
        using var document = JsonDocument.Parse(changesJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        return document.RootElement
            .EnumerateObject()
            .Select(property => new AuditChangeDto(
                property.Name,
                Text(property.Value, "old"),
                Text(property.Value, "new")))
            .ToList();
    }

    /// <summary>
    /// Plates are stored compact ("34ABC123"); they are shown as everywhere else in the API ("34 ABC 123").
    /// </summary>
    public static IReadOnlyList<AuditChangeDto> ForDisplay(string entityName, IReadOnlyList<AuditChangeDto> changes) =>
        entityName != AuditNames.Bus
            ? changes
            : changes
                .Select(c => c.Property == nameof(Bus.PlateNumber)
                    ? c with { OldValue = FormatPlate(c.OldValue), NewValue = FormatPlate(c.NewValue) }
                    : c)
                .ToList();

    private static string? FormatPlate(string? plate) => plate is null ? null : PlateNumbers.Format(plate);

    private static string? Text(JsonElement change, string name)
    {
        if (change.ValueKind != JsonValueKind.Object || !change.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    /// <summary>Entity ids are stored in Guid "D" form; accept any Guid spelling in the filter.</summary>
    public static string NormalizeEntityId(string entityId) =>
        Guid.TryParse(entityId.Trim(), out var id) ? id.ToString() : entityId.Trim();
}
