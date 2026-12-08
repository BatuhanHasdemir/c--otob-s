using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using BusTicket.Contracts.Audit;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BusTicket.Infrastructure.Audit;

/// <summary>How an audit record finds its company: directly, or through the trip, booking, payment, bus type or user.</summary>
internal enum CompanyLinkKind
{
    Direct,
    Trip,
    Booking,
    Payment,
    BusType,
    User,
}

internal readonly record struct CompanyLink(CompanyLinkKind Kind, Guid? Id);

/// <summary>A role id whose name is looked up before the record is written.</summary>
internal readonly record struct RoleRef(Guid RoleId);

internal sealed record AuditChange(string Property, object? Old, object? New);

internal sealed class AuditDraft(string action, string entityName, Guid entityId, CompanyLink link)
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        // Keep Turkish letters readable in the database; HTML-sensitive characters are still escaped.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public string Action { get; } = action;

    public string EntityName { get; } = entityName;

    public Guid EntityId { get; } = entityId;

    public CompanyLink Link { get; } = link;

    public List<AuditChange> Changes { get; } = [];

    /// <summary><c>{"Status":{"old":"Scheduled","new":"Cancelled"}}</c>; creations have no old, deletions no new value.</summary>
    public string ToJson(Func<Guid, string?> roleName)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            foreach (var change in Changes)
            {
                writer.WriteStartObject(change.Property);
                if (Action != AuditNames.Created)
                {
                    writer.WritePropertyName("old");
                    WriteValue(writer, change.Old, roleName);
                }

                if (Action != AuditNames.Deleted)
                {
                    writer.WritePropertyName("new");
                    WriteValue(writer, change.New, roleName);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value, Func<Guid, string?> roleName)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case int number:
                writer.WriteNumberValue(number);
                break;
            case decimal amount:
                writer.WriteNumberValue(amount);
                break;
            case DateTime time:
                writer.WriteStringValue(DateTime.SpecifyKind(time, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture));
                break;
            case Guid id:
                writer.WriteStringValue(id);
                break;
            case Enum named:
                writer.WriteStringValue(named.ToString());
                break;
            case RoleRef role:
                writer.WriteStringValue(roleName(role.RoleId) ?? role.RoleId.ToString());
                break;
            default:
                throw new InvalidOperationException($"Audit value of type {value.GetType().Name} is not supported.");
        }
    }
}

/// <summary>
/// What is audited (PLAN.md §9): Company, BusType (with its seat template), Bus, Trip, Booking, Ticket, Refund
/// and users (role, company, active flag). Only the properties listed here are ever written: an allow-list,
/// so a property added later stays out until someone decides it belongs. Personal data (passenger names,
/// emails, full names) and secrets (password hash, security stamp, token and request hashes) are not listed.
/// Seat rows and role links are folded into their bus type's or user's record instead of getting their own.
/// </summary>
internal static class AuditPolicy
{
    private static readonly string[] CompanyProperties = [nameof(Company.Name), nameof(Company.IsActive)];
    private static readonly string[] BusTypeProperties = [nameof(BusType.Name)];
    private static readonly string[] BusProperties = [nameof(Bus.PlateNumber), nameof(Bus.BusTypeId), nameof(Bus.IsActive)];

    private static readonly string[] TripProperties =
    [
        nameof(Trip.BusId), nameof(Trip.OriginCityId), nameof(Trip.DestinationCityId), nameof(Trip.DepartureUtc),
        nameof(Trip.ArrivalUtc), nameof(Trip.Price), nameof(Trip.ListPrice), nameof(Trip.Status),
    ];

    private static readonly string[] BookingProperties =
    [
        nameof(Booking.Pnr), nameof(Booking.TripId), nameof(Booking.Status), nameof(Booking.TotalAmount),
        nameof(Booking.ConfirmedAtUtc), nameof(Booking.FailureCode),
    ];

    private static readonly string[] TicketProperties =
    [
        nameof(Ticket.BookingId), nameof(Ticket.SeatNumber), nameof(Ticket.Price), nameof(Ticket.Status),
        nameof(Ticket.CancelledAtUtc),
    ];

    private static readonly string[] RefundProperties =
    [
        nameof(Refund.PaymentId), nameof(Refund.TicketId), nameof(Refund.Amount), nameof(Refund.RatePercent),
        nameof(Refund.Reason), nameof(Refund.Status),
    ];

    private static readonly string[] UserProperties = [nameof(ApplicationUser.CompanyId), nameof(ApplicationUser.IsActive)];

    public static List<AuditDraft> Collect(IReadOnlyList<EntityEntry> entries)
    {
        var drafts = new List<AuditDraft>();
        foreach (var entry in entries.Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var draft = entry.Entity switch
            {
                Company company => Draft(entry, AuditNames.Company, company.Id, Direct(company.Id), CompanyProperties),
                BusType busType => Draft(entry, AuditNames.BusType, busType.Id, Direct(busType.CompanyId), BusTypeProperties),
                Bus bus => Draft(entry, AuditNames.Bus, bus.Id, Direct(bus.CompanyId), BusProperties),
                Trip trip => Draft(entry, AuditNames.Trip, trip.Id, Direct(trip.CompanyId), TripProperties),
                Booking booking => Draft(entry, AuditNames.Booking, booking.Id, new(CompanyLinkKind.Trip, booking.TripId), BookingProperties),
                Ticket ticket => Draft(entry, AuditNames.Ticket, ticket.Id, new(CompanyLinkKind.Booking, ticket.BookingId), TicketProperties),
                Refund refund => Draft(entry, AuditNames.Refund, refund.Id, new(CompanyLinkKind.Payment, refund.PaymentId), RefundProperties),
                ApplicationUser user => Draft(entry, AuditNames.User, user.Id, Direct(user.CompanyId), UserProperties),
                _ => null,
            };

            if (draft is not null)
            {
                drafts.Add(draft);
            }
        }

        AddSeatTemplateChanges(entries, drafts);
        AddRoleChanges(entries, drafts);

        // A bare "Updated" whose changed properties are all outside the allow-list says nothing; drop it.
        drafts.RemoveAll(d => d.Action == AuditNames.Updated && d.Changes.Count == 0);
        return drafts;
    }

    private static CompanyLink Direct(Guid? companyId) => new(CompanyLinkKind.Direct, companyId);

    private static AuditDraft? Draft(EntityEntry entry, string entityName, Guid id, CompanyLink link, string[] properties)
    {
        var action = entry.State switch
        {
            EntityState.Added => AuditNames.Created,
            EntityState.Deleted => AuditNames.Deleted,
            _ => AuditNames.Updated,
        };

        var draft = new AuditDraft(action, entityName, id, link);
        foreach (var name in properties)
        {
            var property = entry.Property(name);
            switch (entry.State)
            {
                case EntityState.Added when property.CurrentValue is not null:
                    draft.Changes.Add(new(name, null, property.CurrentValue));
                    break;
                case EntityState.Deleted when property.OriginalValue is not null:
                    draft.Changes.Add(new(name, property.OriginalValue, null));
                    break;
                case EntityState.Modified when property.IsModified && !Equals(property.OriginalValue, property.CurrentValue):
                    draft.Changes.Add(new(name, property.OriginalValue, property.CurrentValue));
                    break;
            }
        }

        return draft;
    }

    /// <summary>
    /// A bus type's seats are replaced as a whole on every edit, which would otherwise mean dozens of rows.
    /// Instead the bus type's record gets the seat count and a compact layout before and after, and only when
    /// the layout really changed.
    /// </summary>
    private static void AddSeatTemplateChanges(IReadOnlyList<EntityEntry> entries, List<AuditDraft> drafts)
    {
        var seatGroups = entries
            .Where(e => e.Entity is BusTypeSeat)
            .GroupBy(e => ((BusTypeSeat)e.Entity).BusTypeId)
            .Where(g => g.Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted));

        foreach (var seats in seatGroups)
        {
            var before = Layout(seats.Where(e => e.State is not EntityState.Added), original: true);
            var after = Layout(seats.Where(e => e.State is not EntityState.Deleted), original: false);
            if (before.Layout == after.Layout)
            {
                continue;
            }

            var draft = drafts.FirstOrDefault(d => d.EntityName == AuditNames.BusType && d.EntityId == seats.Key);
            if (draft is null)
            {
                draft = new AuditDraft(AuditNames.Updated, AuditNames.BusType, seats.Key, new(CompanyLinkKind.BusType, seats.Key));
                drafts.Add(draft);
            }

            draft.Changes.Add(new(AuditNames.SeatCountProperty, before.Count, after.Count));
            draft.Changes.Add(new(AuditNames.SeatLayoutProperty, before.Layout, after.Layout));
        }
    }

    /// <summary>"1:1.1 2:1.3-3 3:1.4-2" = seat:row.column, then -adjacent seat; ordered by seat number.</summary>
    private static (int? Count, string? Layout) Layout(IEnumerable<EntityEntry> seats, bool original)
    {
        var parts = seats
            .Select(e => original ? e.OriginalValues : e.CurrentValues)
            .Select(v => (
                Number: v.GetValue<int>(nameof(BusTypeSeat.SeatNumber)),
                Row: v.GetValue<int>(nameof(BusTypeSeat.Row)),
                Column: v.GetValue<int>(nameof(BusTypeSeat.Column)),
                Adjacent: v.GetValue<int?>(nameof(BusTypeSeat.AdjacentSeatNumber))))
            .OrderBy(s => s.Number)
            .Select(s => string.Create(
                CultureInfo.InvariantCulture,
                $"{s.Number}:{s.Row}.{s.Column}{(s.Adjacent is { } adjacent ? $"-{adjacent}" : string.Empty)}"))
            .ToList();

        return parts.Count == 0 ? (null, null) : (parts.Count, string.Join(' ', parts));
    }

    /// <summary>Role links (AspNetUserRoles) are recorded as the user's <c>Role</c> property.</summary>
    private static void AddRoleChanges(IReadOnlyList<EntityEntry> entries, List<AuditDraft> drafts)
    {
        foreach (var entry in entries.Where(e => e.Entity is IdentityUserRole<Guid>
                     && e.State is EntityState.Added or EntityState.Deleted))
        {
            var link = (IdentityUserRole<Guid>)entry.Entity;
            var draft = drafts.FirstOrDefault(d => d.EntityName == AuditNames.User && d.EntityId == link.UserId);
            if (draft is null)
            {
                draft = new AuditDraft(AuditNames.Updated, AuditNames.User, link.UserId, new(CompanyLinkKind.User, link.UserId));
                drafts.Add(draft);
            }

            var role = new RoleRef(link.RoleId);
            draft.Changes.Add(entry.State == EntityState.Added
                ? new AuditChange(AuditNames.RoleProperty, null, role)
                : new AuditChange(AuditNames.RoleProperty, role, null));
        }
    }
}
