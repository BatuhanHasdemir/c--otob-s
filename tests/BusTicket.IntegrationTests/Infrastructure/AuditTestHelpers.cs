using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Infrastructure;

public static class AuditTestHelpers
{
    public static Task<PagedResult<AuditLogDto>> CompanyAuditAsync(HttpClient companyClient, string query = "") =>
        GetAsync<PagedResult<AuditLogDto>>(companyClient, $"/api/company/audit-logs?size=100{query}");

    public static Task<PagedResult<AuditLogDto>> AdminAuditAsync(HttpClient platformClient, string query = "") =>
        GetAsync<PagedResult<AuditLogDto>>(platformClient, $"/api/admin/audit-logs?size=100{query}");

    /// <summary>The records about one entity, oldest first.</summary>
    public static async Task<List<AuditLogDto>> HistoryAsync(
        HttpClient client, string entity, Guid entityId, bool platform = false)
    {
        var query = $"&entity={entity}&entityId={entityId}";
        var page = platform ? await AdminAuditAsync(client, query) : await CompanyAuditAsync(client, query);
        return page.Items.OrderBy(a => a.Id).ToList();
    }

    public static AuditChangeDto Change(this AuditLogDto log, string property) =>
        log.Changes.Single(c => c.Property == property);

    /// <summary>Every stored record straight from the database (no API filtering), for "never stored" checks.</summary>
    public static Task<List<AuditLog>> AllRecordsAsync(BusTicketApiFactory factory) =>
        BookingTestHelpers.QueryAsync(factory, db => db.AuditLogs.AsNoTracking().ToListAsync(AuthTestHelpers.Ct));
}
