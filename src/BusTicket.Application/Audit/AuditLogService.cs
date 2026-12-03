using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Audit;
using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Audit;

public interface IAuditLogService
{
    /// <summary>The caller's company's records only (CompanyAdmin).</summary>
    Task<PagedResult<AuditLogDto>> ListForCompanyAsync(AuditLogQuery query, CancellationToken cancellationToken);

    /// <summary>Every company's records, optionally one company's (PlatformAdmin).</summary>
    Task<PagedResult<AuditLogDto>> ListAllAsync(AdminAuditLogQuery query, CancellationToken cancellationToken);
}

/// <summary>
/// Reads the append-only audit log (PLAN.md §9). There is deliberately no way to change or delete records.
/// Readable names (actor emails, entity labels, company names) are looked up live and filtered by
/// <see cref="AuditViewer"/>, because the records themselves hold no personal data.
/// </summary>
public sealed class AuditLogService(IApplicationDbContext db, IIdentityService identity, ICurrentUser currentUser)
    : IAuditLogService
{
    public Task<PagedResult<AuditLogDto>> ListForCompanyAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        // From the token, never from the request (PLAN.md §3).
        var companyId = currentUser.RequireCompanyId();
        return ListAsync(query, companyId, new AuditViewer(companyId), cancellationToken);
    }

    public Task<PagedResult<AuditLogDto>> ListAllAsync(AdminAuditLogQuery query, CancellationToken cancellationToken) =>
        ListAsync(query, query.CompanyId, AuditViewer.Platform, cancellationToken);

    private async Task<PagedResult<AuditLogDto>> ListAsync(
        AuditLogQuery query, Guid? companyId, AuditViewer viewer, CancellationToken cancellationToken)
    {
        var logs = db.AuditLogs.AsNoTracking();
        if (companyId is { } company)
        {
            logs = logs.Where(a => a.CompanyId == company);
        }

        if (query.DateFrom is { } from)
        {
            var startUtc = TurkeyTime.DayRangeUtc(from).StartUtc;
            logs = logs.Where(a => a.OccurredAtUtc >= startUtc);
        }

        if (query.DateTo is { } to)
        {
            var endUtc = TurkeyTime.DayRangeUtc(to).EndUtc;
            logs = logs.Where(a => a.OccurredAtUtc < endUtc);
        }

        if (query.Entity is { } entity)
        {
            logs = logs.Where(a => a.EntityName == entity);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            var entityId = AuditLogMapping.NormalizeEntityId(query.EntityId);
            logs = logs.Where(a => a.EntityId == entityId);
        }

        var totalCount = await logs.CountAsync(cancellationToken);
        var page = await logs
            .OrderByDescending(a => a.Id)
            .Skip((query.Page - 1) * query.Size)
            .Take(query.Size)
            .ToListAsync(cancellationToken);

        var userIds = page
            .Select(a => a.UserId)
            .OfType<Guid>()
            .Concat(IdsOf(page, AuditNames.User))
            .ToHashSet();
        var users = await identity.DescribeUsersAsync(userIds, cancellationToken);
        var labels = await LoadLabelsAsync(page, users, viewer, cancellationToken);
        var pageCompanyIds = page.Select(a => a.CompanyId).OfType<Guid>().Distinct().ToList();
        var companyNames = await db.Companies
            .Where(c => pageCompanyIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var items = page
            .Select(a =>
            {
                var label = labels.GetValueOrDefault((a.EntityName, a.EntityId));
                return new AuditLogDto(
                    a.Id,
                    a.OccurredAtUtc,
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    label.Text,
                    label.TimeUtc,
                    a.CompanyId,
                    a.CompanyId is { } id ? companyNames.GetValueOrDefault(id) : null,
                    AuditLogMapping.Actor(a.UserId, a.IpAddress, a.UserId is { } u ? users.GetValueOrDefault(u) : null, viewer),
                    viewer.IsPlatform ? a.IpAddress : null,
                    AuditLogMapping.ForDisplay(a.EntityName, AuditLogMapping.ParseChanges(a.ChangesJson)));
            })
            .ToList();

        return new PagedResult<AuditLogDto>(items, query.Page, query.Size, totalCount);
    }

    private static List<Guid> IdsOf(IEnumerable<AuditLog> logs, string entityName) =>
        logs.Where(a => a.EntityName == entityName)
            .Select(a => Guid.TryParse(a.EntityId, out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();

    /// <summary>
    /// Current names of the records on the page. Queries cross the company isolation filter on purpose: the
    /// page is already limited to the viewer's company, and a platform admin has no company of their own.
    /// Deleted records have no label; their last values are in the changes.
    /// </summary>
    private async Task<Dictionary<(string Entity, string Id), (string? Text, DateTime? TimeUtc)>> LoadLabelsAsync(
        IReadOnlyList<AuditLog> page,
        IReadOnlyDictionary<Guid, AuthUser> users,
        AuditViewer viewer,
        CancellationToken cancellationToken)
    {
        var labels = new Dictionary<(string Entity, string Id), (string? Text, DateTime? TimeUtc)>();
        void Add(string entity, Guid id, string? text, DateTime? timeUtc = null) =>
            labels[(entity, id.ToString())] = (text, timeUtc);

        var companyIds = IdsOf(page, AuditNames.Company);
        foreach (var c in await db.Companies.Where(c => companyIds.Contains(c.Id)).Select(c => new { c.Id, c.Name })
                     .ToListAsync(cancellationToken))
        {
            Add(AuditNames.Company, c.Id, c.Name);
        }

        var busTypeIds = IdsOf(page, AuditNames.BusType);
        foreach (var b in await db.BusTypes.IgnoreQueryFilters([QueryFilters.CompanyIsolation])
                     .Where(b => busTypeIds.Contains(b.Id)).Select(b => new { b.Id, b.Name })
                     .ToListAsync(cancellationToken))
        {
            Add(AuditNames.BusType, b.Id, b.Name);
        }

        var busIds = IdsOf(page, AuditNames.Bus);
        foreach (var b in await db.Buses.IgnoreQueryFilters([QueryFilters.CompanyIsolation])
                     .Where(b => busIds.Contains(b.Id)).Select(b => new { b.Id, b.PlateNumber })
                     .ToListAsync(cancellationToken))
        {
            Add(AuditNames.Bus, b.Id, PlateNumbers.Format(b.PlateNumber));
        }

        var tripIds = IdsOf(page, AuditNames.Trip);
        var trips = await (
                from trip in db.Trips.IgnoreQueryFilters([QueryFilters.CompanyIsolation])
                join origin in db.Cities on trip.OriginCityId equals origin.Id
                join destination in db.Cities on trip.DestinationCityId equals destination.Id
                where tripIds.Contains(trip.Id)
                select new { trip.Id, Origin = origin.Name, Destination = destination.Name, trip.DepartureUtc })
            .ToListAsync(cancellationToken);
        foreach (var t in trips)
        {
            Add(AuditNames.Trip, t.Id, $"{t.Origin} → {t.Destination}", t.DepartureUtc);
        }

        var bookingIds = IdsOf(page, AuditNames.Booking);
        foreach (var b in await db.Bookings.Where(b => bookingIds.Contains(b.Id)).Select(b => new { b.Id, b.Pnr })
                     .ToListAsync(cancellationToken))
        {
            Add(AuditNames.Booking, b.Id, b.Pnr);
        }

        var ticketIds = IdsOf(page, AuditNames.Ticket);
        var tickets = await (
                from ticket in db.Tickets
                join booking in db.Bookings on ticket.BookingId equals booking.Id
                where ticketIds.Contains(ticket.Id)
                select new { ticket.Id, booking.Pnr })
            .ToListAsync(cancellationToken);
        foreach (var t in tickets)
        {
            Add(AuditNames.Ticket, t.Id, t.Pnr);
        }

        var refundIds = IdsOf(page, AuditNames.Refund);
        var refunds = await (
                from refund in db.Refunds
                join payment in db.Payments on refund.PaymentId equals payment.Id
                join booking in db.Bookings on payment.BookingId equals booking.Id
                where refundIds.Contains(refund.Id)
                select new { refund.Id, booking.Pnr })
            .ToListAsync(cancellationToken);
        foreach (var r in refunds)
        {
            Add(AuditNames.Refund, r.Id, r.Pnr);
        }

        foreach (var userId in IdsOf(page, AuditNames.User))
        {
            if (users.TryGetValue(userId, out var user) && viewer.MayName(user))
            {
                Add(AuditNames.User, userId, user.Email);
            }
        }

        return labels;
    }
}
