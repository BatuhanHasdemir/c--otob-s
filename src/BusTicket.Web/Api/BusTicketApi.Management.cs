using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Fleet;
using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Api;

// The company panel (api/company/..., CompanyAdmin) and the platform panel (api/admin/..., PlatformAdmin).
// The server decides the company from the token and checks every role; the client only shows the menus.
public sealed partial class BusTicketApi
{
    // ------------------------------------------------------------ Company: overview

    /// <summary>The first screen of the company panel; every figure is computed by the server (phase 14).</summary>
    public Task<CompanySummaryDto> GetCompanySummaryAsync(CancellationToken cancellationToken = default) =>
        GetAsync<CompanySummaryDto>("api/company/summary", cancellationToken);

    // ------------------------------------------------------------ Company: bus types

    public Task<List<BusTypeSummaryDto>> GetBusTypesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<BusTypeSummaryDto>>("api/company/bus-types", cancellationToken);

    public Task<BusTypeDto> GetBusTypeAsync(Guid busTypeId, CancellationToken cancellationToken = default) =>
        GetAsync<BusTypeDto>($"api/company/bus-types/{busTypeId}", cancellationToken);

    public Task<BusTypeDto> CreateBusTypeAsync(SaveBusTypeRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BusTypeDto>(HttpMethod.Post, "api/company/bus-types", request, cancellationToken);

    public Task<BusTypeDto> UpdateBusTypeAsync(Guid busTypeId, SaveBusTypeRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BusTypeDto>(HttpMethod.Put, $"api/company/bus-types/{busTypeId}", request, cancellationToken);

    public Task DeleteBusTypeAsync(Guid busTypeId, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"api/company/bus-types/{busTypeId}", cancellationToken);

    // ------------------------------------------------------------ Company: buses

    public Task<List<BusDto>> GetBusesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<BusDto>>("api/company/buses", cancellationToken);

    public Task<BusDto> CreateBusAsync(CreateBusRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BusDto>(HttpMethod.Post, "api/company/buses", request, cancellationToken);

    public Task<BusDto> UpdateBusAsync(Guid busId, UpdateBusRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BusDto>(HttpMethod.Put, $"api/company/buses/{busId}", request, cancellationToken);

    public Task DeleteBusAsync(Guid busId, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"api/company/buses/{busId}", cancellationToken);

    // ------------------------------------------------------------ Company: trips

    /// <param name="dateFrom">Europe/Istanbul calendar day, inclusive.</param>
    /// <param name="dateTo">Europe/Istanbul calendar day, inclusive.</param>
    public Task<PagedResult<CompanyTripDto>> GetCompanyTripsAsync(
        DateOnly? dateFrom, DateOnly? dateTo, int page, int size, CancellationToken cancellationToken = default) =>
        GetAsync<PagedResult<CompanyTripDto>>(
            QueryString.Build(
                "api/company/trips",
                ("dateFrom", QueryString.Day(dateFrom)),
                ("dateTo", QueryString.Day(dateTo)),
                ("page", QueryString.Number(page)),
                ("size", QueryString.Number(size))),
            cancellationToken);

    public Task<CompanyTripDto> GetCompanyTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        GetAsync<CompanyTripDto>($"api/company/trips/{tripId}", cancellationToken);

    public Task<CompanyTripDto> CreateTripAsync(SaveTripRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CompanyTripDto>(HttpMethod.Post, "api/company/trips", request, cancellationToken);

    public Task<BulkCreateTripsResultDto> CreateTripsBulkAsync(CreateTripsBulkRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BulkCreateTripsResultDto>(HttpMethod.Post, "api/company/trips/bulk", request, cancellationToken);

    public Task<CompanyTripDto> UpdateTripAsync(Guid tripId, SaveTripRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CompanyTripDto>(HttpMethod.Put, $"api/company/trips/{tripId}", request, cancellationToken);

    public Task DeleteTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, $"api/company/trips/{tripId}", cancellationToken);

    /// <summary>Cancels the trip and every active ticket on it; each ticket is refunded in full (PLAN.md §5.4).</summary>
    public Task<TripCancellationDto> CancelTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        SendAsync<TripCancellationDto>(HttpMethod.Post, $"api/company/trips/{tripId}/cancel", body: null, cancellationToken);

    // ------------------------------------------------------------ Audit log

    public Task<PagedResult<AuditLogDto>> GetCompanyAuditLogsAsync(AuditLogQuery query, CancellationToken cancellationToken = default) =>
        GetAsync<PagedResult<AuditLogDto>>(AuditLogUrl("api/company/audit-logs", query, companyId: null), cancellationToken);

    public Task<PagedResult<AuditLogDto>> GetAdminAuditLogsAsync(AdminAuditLogQuery query, CancellationToken cancellationToken = default) =>
        GetAsync<PagedResult<AuditLogDto>>(AuditLogUrl("api/admin/audit-logs", query, query.CompanyId), cancellationToken);

    internal static string AuditLogUrl(string path, AuditLogQuery query, Guid? companyId) =>
        QueryString.Build(
            path,
            ("dateFrom", QueryString.Day(query.DateFrom)),
            ("dateTo", QueryString.Day(query.DateTo)),
            ("entity", query.Entity),
            ("entityId", query.EntityId),
            ("companyId", companyId?.ToString()),
            ("page", QueryString.Number(query.Page)),
            ("size", QueryString.Number(query.Size)));

    // ------------------------------------------------------------ Platform: companies and their admins

    public Task<List<CompanyDto>> GetCompaniesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<CompanyDto>>("api/admin/companies", cancellationToken);

    public Task<CompanyDto> GetCompanyAsync(Guid companyId, CancellationToken cancellationToken = default) =>
        GetAsync<CompanyDto>($"api/admin/companies/{companyId}", cancellationToken);

    public Task<CompanyDto> CreateCompanyAsync(CreateCompanyRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CompanyDto>(HttpMethod.Post, "api/admin/companies", request, cancellationToken);

    public Task<CompanyDto> UpdateCompanyAsync(Guid companyId, UpdateCompanyRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CompanyDto>(HttpMethod.Put, $"api/admin/companies/{companyId}", request, cancellationToken);

    public Task<List<CompanyAdminDto>> GetCompanyAdminsAsync(Guid companyId, CancellationToken cancellationToken = default) =>
        GetAsync<List<CompanyAdminDto>>($"api/admin/companies/{companyId}/admins", cancellationToken);

    public Task<CompanyAdminDto> CreateCompanyAdminAsync(
        Guid companyId, CreateCompanyAdminRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<CompanyAdminDto>(HttpMethod.Post, $"api/admin/companies/{companyId}/admins", request, cancellationToken);

    /// <summary>A deactivated admin cannot sign in and their refresh tokens stop working.</summary>
    public Task SetCompanyAdminActiveAsync(Guid companyId, Guid userId, bool active, CancellationToken cancellationToken = default) =>
        SendAsync(
            HttpMethod.Post,
            $"api/admin/companies/{companyId}/admins/{userId}/{(active ? "activate" : "deactivate")}",
            cancellationToken);
}
