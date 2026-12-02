using BusTicket.Domain.Bookings;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Identity;
using BusTicket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BusTicket.Infrastructure.Audit;

/// <summary>Company ids and role names needed by one batch of audit drafts.</summary>
internal sealed class AuditLookups
{
    public Dictionary<Guid, Guid> TripCompany { get; } = [];

    public Dictionary<Guid, Guid> BookingTrip { get; } = [];

    public Dictionary<Guid, Guid> PaymentBooking { get; } = [];

    public Dictionary<Guid, Guid> BusTypeCompany { get; } = [];

    public Dictionary<Guid, Guid?> UserCompany { get; } = [];

    public Dictionary<Guid, string?> RoleNames { get; } = [];

    public string? RoleName(Guid roleId) => RoleNames.GetValueOrDefault(roleId);

    /// <summary>The company whose data the record is about; null when it belongs to none (passenger accounts).</summary>
    public Guid? CompanyOf(CompanyLink link) => link.Id is not { } id ? null : link.Kind switch
    {
        CompanyLinkKind.Direct => (Guid?)id,
        CompanyLinkKind.Trip => TripCompany.TryGetValue(id, out var company) ? company : (Guid?)null,
        CompanyLinkKind.Booking => BookingTrip.TryGetValue(id, out var trip) ? CompanyOf(new(CompanyLinkKind.Trip, trip)) : (Guid?)null,
        CompanyLinkKind.Payment => PaymentBooking.TryGetValue(id, out var booking) ? CompanyOf(new(CompanyLinkKind.Booking, booking)) : (Guid?)null,
        CompanyLinkKind.BusType => BusTypeCompany.TryGetValue(id, out var owner) ? owner : (Guid?)null,
        CompanyLinkKind.User => UserCompany.GetValueOrDefault(id),
        _ => null,
    };
}

/// <summary>
/// Finds the owning company of each draft (PLAN.md §9; a passenger's purchase belongs to the trip's company).
/// Tracked entities answer first; the rest is read with a few small queries that ignore the company isolation
/// filter on purpose, because the caller (a passenger, a background job) has no company of its own.
/// </summary>
internal static class AuditCompanyResolver
{
    public static async Task<AuditLookups> ResolveAsync(
        DbContext context,
        IReadOnlyList<EntityEntry> entries,
        IReadOnlyList<AuditDraft> drafts,
        bool synchronous,
        CancellationToken cancellationToken)
    {
        var lookups = new AuditLookups();
        foreach (var entry in entries)
        {
            switch (entry.Entity)
            {
                case Trip trip:
                    lookups.TripCompany[trip.Id] = trip.CompanyId;
                    break;
                case Booking booking:
                    lookups.BookingTrip[booking.Id] = booking.TripId;
                    break;
                case Payment payment:
                    lookups.PaymentBooking[payment.Id] = payment.BookingId;
                    break;
                case BusType busType:
                    lookups.BusTypeCompany[busType.Id] = busType.CompanyId;
                    break;
                case ApplicationUser user:
                    lookups.UserCompany[user.Id] = user.CompanyId;
                    break;
                case IdentityRole<Guid> role:
                    lookups.RoleNames[role.Id] = role.Name;
                    break;
            }
        }

        var payments = Missing(drafts, CompanyLinkKind.Payment, lookups.PaymentBooking);
        if (payments.Count > 0)
        {
            var rows = await ToListAsync(
                context.Set<Payment>().Where(p => payments.Contains(p.Id)).Select(p => new { p.Id, p.BookingId }),
                synchronous, cancellationToken);
            rows.ForEach(r => lookups.PaymentBooking[r.Id] = r.BookingId);
        }

        var bookings = Missing(drafts, CompanyLinkKind.Booking, lookups.BookingTrip);
        bookings.UnionWith(lookups.PaymentBooking.Values.Where(b => !lookups.BookingTrip.ContainsKey(b)));
        if (bookings.Count > 0)
        {
            var rows = await ToListAsync(
                context.Set<Booking>().Where(b => bookings.Contains(b.Id)).Select(b => new { b.Id, b.TripId }),
                synchronous, cancellationToken);
            rows.ForEach(r => lookups.BookingTrip[r.Id] = r.TripId);
        }

        var trips = Missing(drafts, CompanyLinkKind.Trip, lookups.TripCompany);
        trips.UnionWith(lookups.BookingTrip.Values.Where(t => !lookups.TripCompany.ContainsKey(t)));
        if (trips.Count > 0)
        {
            var rows = await ToListAsync(
                context.Set<Trip>().IgnoreQueryFilters([CompanyIsolation.FilterName])
                    .Where(t => trips.Contains(t.Id)).Select(t => new { t.Id, t.CompanyId }),
                synchronous, cancellationToken);
            rows.ForEach(r => lookups.TripCompany[r.Id] = r.CompanyId);
        }

        var busTypes = Missing(drafts, CompanyLinkKind.BusType, lookups.BusTypeCompany);
        if (busTypes.Count > 0)
        {
            var rows = await ToListAsync(
                context.Set<BusType>().IgnoreQueryFilters([CompanyIsolation.FilterName])
                    .Where(b => busTypes.Contains(b.Id)).Select(b => new { b.Id, b.CompanyId }),
                synchronous, cancellationToken);
            rows.ForEach(r => lookups.BusTypeCompany[r.Id] = r.CompanyId);
        }

        var users = Missing(drafts, CompanyLinkKind.User, lookups.UserCompany);
        if (users.Count > 0)
        {
            var rows = await ToListAsync(
                context.Set<ApplicationUser>().Where(u => users.Contains(u.Id)).Select(u => new { u.Id, u.CompanyId }),
                synchronous, cancellationToken);
            rows.ForEach(r => lookups.UserCompany[r.Id] = r.CompanyId);
        }

        var roles = drafts
            .SelectMany(d => d.Changes)
            .SelectMany(c => new[] { c.Old, c.New })
            .OfType<RoleRef>()
            .Select(r => r.RoleId)
            .Where(id => !lookups.RoleNames.ContainsKey(id))
            .ToHashSet();
        if (roles.Count > 0)
        {
            var rows = await ToListAsync(
                context.Set<IdentityRole<Guid>>().Where(r => roles.Contains(r.Id)).Select(r => new { r.Id, r.Name }),
                synchronous, cancellationToken);
            rows.ForEach(r => lookups.RoleNames[r.Id] = r.Name);
        }

        return lookups;
    }

    private static HashSet<Guid> Missing<TValue>(
        IReadOnlyList<AuditDraft> drafts, CompanyLinkKind kind, Dictionary<Guid, TValue> known) =>
        drafts
            .Where(d => d.Link.Kind == kind && d.Link.Id is { } id && !known.ContainsKey(id))
            .Select(d => d.Link.Id!.Value)
            .ToHashSet();

    private static async Task<List<T>> ToListAsync<T>(IQueryable<T> query, bool synchronous, CancellationToken cancellationToken) =>
        synchronous ? query.ToList() : await query.ToListAsync(cancellationToken);
}
