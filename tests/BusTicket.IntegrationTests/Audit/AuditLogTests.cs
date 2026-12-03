using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Auth;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Auth;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Fleet;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Common;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuditTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Audit;

/// <summary>PLAN.md §9 and §11: changes are recorded, secrets and personal data are not, companies see only their own.</summary>
public sealed class AuditLogTests(BusTicketApiFactory factory) : IClassFixture<BusTicketApiFactory>
{
    [Fact]
    public async Task Company_admin_changes_are_recorded_with_the_actor_and_the_changed_values()
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(4));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(5), "09:30"));
        var deactivate = await admin.Client.PutAsJsonAsync(
            $"/api/company/buses/{fleet.Bus.Id}", new UpdateBusRequest(fleet.Bus.PlateNumber, fleet.BusType.Id, false), Ct);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        var all = await CompanyAuditAsync(admin.Client);
        Assert.All(all.Items, a => Assert.Equal(admin.CompanyId, a.CompanyId));
        Assert.All(all.Items, a => Assert.Null(a.IpAddress));

        // The helper created the company and the admin account outside a request; the rest was the admin.
        var page = all with { Items = all.Items.Where(a => a.Entity is AuditNames.BusType or AuditNames.Bus or AuditNames.Trip).ToList() };
        Assert.Equal(4, page.Items.Count);
        Assert.All(page.Items, a => Assert.Equal(new AuditActorDto(AuditActorKindDto.CompanyAdmin, admin.User.Id, admin.User.Email), a.Actor));

        // One record for the whole seat template, not one per seat.
        var busType = Assert.Single(page.Items, a => a.Entity == AuditNames.BusType);
        Assert.Equal((AuditNames.Created, fleet.BusType.Id.ToString(), fleet.BusType.Name), (busType.Action, busType.EntityId, busType.EntityLabel));
        Assert.Equal((null, "12"), (busType.Change(AuditNames.SeatCountProperty).OldValue, busType.Change(AuditNames.SeatCountProperty).NewValue));
        Assert.StartsWith("1:1.1 2:1.3-3 3:1.4-2", busType.Change(AuditNames.SeatLayoutProperty).NewValue);

        var tripRecord = Assert.Single(page.Items, a => a.Entity == AuditNames.Trip);
        Assert.Equal((AuditNames.Created, "İstanbul → Ankara"), (tripRecord.Action, tripRecord.EntityLabel));
        Assert.Equal(trip.DepartureUtc, tripRecord.EntityTimeUtc);
        Assert.Equal(nameof(TripStatusDto.Scheduled), tripRecord.Change("Status").NewValue);
        Assert.Equal(trip.DepartureUtc, DateTime.Parse(tripRecord.Change("DepartureUtc").NewValue!, null, System.Globalization.DateTimeStyles.RoundtripKind));

        var busRecords = page.Items.Where(a => a.Entity == AuditNames.Bus).OrderBy(a => a.Id).ToList();
        Assert.Equal([AuditNames.Created, AuditNames.Updated], busRecords.Select(a => a.Action));
        Assert.Equal(new AuditChangeDto("IsActive", "true", "false"), Assert.Single(busRecords[1].Changes));

        // Plates read as everywhere else in the API ("34 ABC 123"), although they are stored compact.
        Assert.All(busRecords, a => Assert.Equal(fleet.Bus.PlateNumber, a.EntityLabel));
        Assert.Equal(fleet.Bus.PlateNumber, busRecords[0].Change("PlateNumber").NewValue);
    }

    [Fact]
    public async Task A_seat_template_edit_records_the_layout_before_and_after_only_when_it_changes()
    {
        var admin = await CompanyAdminAsync(factory);
        var busType = await CreateBusTypeAsync(admin.Client, seats: TwoPlusOne(4));

        await PutBusTypeAsync(admin.Client, busType.Id, new SaveBusTypeRequest(busType.Name, TwoPlusOne(5)));
        await PutBusTypeAsync(admin.Client, busType.Id, new SaveBusTypeRequest("Yeni Ad", TwoPlusOne(5)));

        var history = await HistoryAsync(admin.Client, AuditNames.BusType, busType.Id);
        Assert.Equal(3, history.Count);
        Assert.Equal(new AuditChangeDto(AuditNames.SeatCountProperty, "12", "15"), history[1].Change(AuditNames.SeatCountProperty));
        Assert.DoesNotContain(history[1].Changes, c => c.Property == "Name");

        // Renaming replaces the seat rows too, but the layout is the same, so only the name is recorded.
        Assert.Equal(new AuditChangeDto("Name", busType.Name, "Yeni Ad"), Assert.Single(history[2].Changes));
    }

    [Fact]
    public async Task A_purchase_is_recorded_under_the_trip_company_without_the_passengers_personal_data()
    {
        var trip = await CreateBookableTripAsync(factory);
        var passenger = await PassengerAsync(factory);
        var secretName = $"Gizli Yolcu {Guid.NewGuid():N}"[..30];
        var booking = await BuyAsync(passenger.Client, Request(trip.TripId, Success, P(1, Contracts.Common.GenderDto.Female, secretName)));

        var companyView = await CompanyAuditAsync(trip.Admin.Client, $"&entityId={booking.Tickets[0].TicketId}");
        var ticket = Assert.Single(companyView.Items);
        Assert.Equal((AuditNames.Ticket, AuditNames.Created, booking.Pnr), (ticket.Entity, ticket.Action, ticket.EntityLabel));
        Assert.Equal(new AuditActorDto(AuditActorKindDto.Passenger, null, null), ticket.Actor);
        Assert.Equal(["BookingId", "SeatNumber", "Price", "Status"], ticket.Changes.Select(c => c.Property));

        var bookingHistory = (await CompanyAuditAsync(trip.Admin.Client, $"&entity=Booking")).Items
            .Where(a => a.EntityLabel == booking.Pnr).OrderBy(a => a.Id).ToList();
        Assert.Equal([AuditNames.Created, AuditNames.Updated], bookingHistory.Select(a => a.Action));
        Assert.Equal(new AuditChangeDto("Status", "PendingPayment", "Confirmed"), bookingHistory[1].Change("Status"));

        // The platform admin sees who it was by id, still not by name or email.
        var platform = await PlatformAdminClientAsync(factory);
        var platformView = Assert.Single((await AdminAuditAsync(platform, $"&entityId={booking.Tickets[0].TicketId}")).Items);
        Assert.Equal(new AuditActorDto(AuditActorKindDto.Passenger, passenger.Auth.User.Id, null), platformView.Actor);

        var stored = await AllRecordsAsync(factory);
        Assert.DoesNotContain(stored, a => a.ChangesJson.Contains(secretName, StringComparison.Ordinal));
        Assert.DoesNotContain(stored, a => a.ChangesJson.Contains(passenger.Auth.User.Email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Cancellations_and_refunds_are_recorded_for_the_company()
    {
        var trip = await CreateBookableTripAsync(factory, price: 500m, daysAhead: 10);
        var passenger = await PassengerAsync(factory);
        var booking = await BuyAsync(passenger.Client, Request(
            trip.TripId, Success, P(1, Contracts.Common.GenderDto.Female), P(4, Contracts.Common.GenderDto.Male)));
        await CancelTicketAsync(passenger.Client, booking.Seat(1).TicketId);
        factory.Payments.RejectRefunds = true;
        try
        {
            await CancelTripAsync(trip.Admin.Client, trip.TripId);
        }
        finally
        {
            factory.Payments.RejectRefunds = false;
        }

        var refunds = (await CompanyAuditAsync(trip.Admin.Client, "&entity=Refund")).Items
            .Where(a => a.EntityLabel == booking.Pnr).OrderBy(a => a.Id).ToList();
        Assert.Equal(
            [("PassengerCancellation", "Created"), ("PassengerCancellation", "Updated"), ("TripCancellation", "Created"), ("TripCancellation", "Updated")],
            refunds.Select(r => (Reason(r, refunds), r.Action)));
        Assert.Equal(new AuditChangeDto("Status", "Pending", "Succeeded"), refunds[1].Change("Status"));
        Assert.Equal(new AuditChangeDto("Status", "Pending", "Failed"), refunds[3].Change("Status"));

        var cancelledTrip = (await HistoryAsync(trip.Admin.Client, AuditNames.Trip, trip.TripId)).Last();
        Assert.Equal(new AuditChangeDto("Status", "Scheduled", "Cancelled"), Assert.Single(cancelledTrip.Changes));
        Assert.Equal(AuditActorKindDto.CompanyAdmin, cancelledTrip.Actor.Kind);

        var ticketByCompany = (await HistoryAsync(trip.Admin.Client, AuditNames.Ticket, booking.Seat(4).TicketId)).Last();
        Assert.Equal(new AuditChangeDto("Status", "Active", "CancelledByCompany"), ticketByCompany.Change("Status"));
    }

    [Fact]
    public async Task Company_admins_see_only_records_about_their_own_company()
    {
        var a = await CompanyAdminAsync(factory);
        var b = await CompanyAdminAsync(factory);
        var busTypeOfB = await CreateBusTypeAsync(b.Client);
        await CreateBusTypeAsync(a.Client);

        Assert.All((await CompanyAuditAsync(a.Client)).Items, r => Assert.Equal(a.CompanyId, r.CompanyId));
        Assert.Empty((await CompanyAuditAsync(a.Client, $"&entityId={busTypeOfB.Id}")).Items);
        Assert.Single((await CompanyAuditAsync(b.Client, $"&entityId={busTypeOfB.Id}")).Items);

        // The company comes from the token; a company id in the query is not even accepted as a filter.
        Assert.All((await CompanyAuditAsync(a.Client, $"&companyId={b.CompanyId}")).Items, r => Assert.Equal(a.CompanyId, r.CompanyId));
    }

    [Fact]
    public async Task Admin_accounts_are_recorded_without_secrets_and_named_only_to_who_may_know_them()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var company = await ReadAsync<CompanyDto>(await platform.PostAsJsonAsync(
            "/api/admin/companies", new CreateCompanyRequest($"Denetim {Guid.NewGuid():N}"[..30]), Ct));
        var email = NewEmail("denetim");
        var created = await platform.PostAsJsonAsync(
            $"/api/admin/companies/{company.Id}/admins", new CreateCompanyAdminRequest(email, "Denetim Yöneticisi", DefaultPassword), Ct);
        var newAdmin = await ReadAsync<CompanyAdminDto>(created);

        var auth = await LoginAsync(factory.CreateClient(), email, DefaultPassword);
        var changed = await factory.CreateAuthenticatedClient(auth.AccessToken).PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest(DefaultPassword, "a-brand-new-password"), Ct);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var deactivated = await platform.PostAsync($"/api/admin/companies/{company.Id}/admins/{newAdmin.Id}/deactivate", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, deactivated.StatusCode);

        // Created (company, active), then the role link, then the deactivation; the password change left nothing.
        var history = await HistoryAsync(platform, AuditNames.User, newAdmin.Id, platform: true);
        Assert.Equal(
            [
                [new AuditChangeDto("CompanyId", null, company.Id.ToString()), new AuditChangeDto("IsActive", null, "true")],
                [new AuditChangeDto(AuditNames.RoleProperty, null, Roles.CompanyAdmin)],
                [new AuditChangeDto("IsActive", "true", "false")],
            ],
            history.Select(h => h.Changes.ToArray()));
        Assert.All(history, h => Assert.Equal((email, company.Id), (h.EntityLabel, h.CompanyId)));
        Assert.Equal(AuditActorKindDto.PlatformAdmin, history[2].Actor.Kind);
        Assert.NotNull(history[2].Actor.Email);

        // A colleague in the company sees the deactivation, but not who the platform admin is.
        var colleague = await CompanyAdminAsync(factory, company.Id);
        var colleagueView = (await HistoryAsync(colleague.Client, AuditNames.User, newAdmin.Id)).Last();
        Assert.Equal(new AuditActorDto(AuditActorKindDto.PlatformAdmin, null, null), colleagueView.Actor);
        Assert.Equal(email, colleagueView.EntityLabel);

        var stored = (await AllRecordsAsync(factory)).Where(r => r.EntityId == newAdmin.Id.ToString()).ToList();
        Assert.Equal(3, stored.Count);
        Assert.All(stored, r =>
        {
            foreach (var secret in new[] { "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "Email", email, "Denetim Yöneticisi" })
            {
                Assert.DoesNotContain(secret, r.ChangesJson, StringComparison.OrdinalIgnoreCase);
            }
        });
    }

    [Fact]
    public async Task Lockout_is_recorded_once_and_refresh_token_reuse_is_recorded()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var passenger = await RegisterAsync(factory.CreateClient());
        var rotated = await PostRefreshAsync(factory.CreateClient(), passenger.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostRefreshAsync(factory.CreateClient(), passenger.RefreshToken)).StatusCode);

        for (var attempt = 0; attempt < 7; attempt++)
        {
            await PostLoginAsync(factory.CreateClient(), passenger.User.Email, "wrong-password-123");
        }

        var events = (await HistoryAsync(platform, AuditNames.User, passenger.User.Id, platform: true))
            .Where(h => h.Action is not (AuditNames.Created or AuditNames.Updated))
            .Select(h => h.Action)
            .ToList();
        Assert.Equal([AuditNames.RefreshTokenReuseDetected, AuditNames.AccountLockedOut], events);
    }

    [Fact]
    public async Task Background_work_is_recorded_as_the_system()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var seededAdminId = await QueryAsync(factory, db => db.Users
            .Where(u => u.Email == BusTicketApiFactory.PlatformAdminEmail).Select(u => u.Id).SingleAsync(Ct));

        // The first platform admin is seeded at startup, outside any request.
        var created = (await HistoryAsync(platform, AuditNames.User, seededAdminId, platform: true)).First();
        Assert.Equal(new AuditActorDto(AuditActorKindDto.System, null, null), created.Actor);
        Assert.Null(created.CompanyId);
    }

    [Fact]
    public async Task Audit_records_cannot_be_changed_or_deleted()
    {
        await CreateCompanyAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var record = await db.AuditLogs.OrderBy(a => a.Id).FirstAsync(Ct);

        db.Entry(record).State = EntityState.Modified;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
        db.Entry(record).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
        db.ChangeTracker.Clear();

        // Raw SQL bypasses the interceptor; the database triggers stop it.
        var update = await Assert.ThrowsAsync<SqliteException>(() =>
            db.AuditLogs.Where(a => a.Id == record.Id).ExecuteUpdateAsync(s => s.SetProperty(a => a.Action, "Forged"), Ct));
        Assert.Contains("append-only", update.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<SqliteException>(() => db.AuditLogs.Where(a => a.Id == record.Id).ExecuteDeleteAsync(Ct));

        var unchanged = await db.AuditLogs.AsNoTracking().SingleAsync(a => a.Id == record.Id, Ct);
        Assert.Equal(record.Action, unchanged.Action);
    }

    [Fact]
    public async Task A_change_that_fails_to_save_leaves_no_record()
    {
        var existingName = $"Tekil Firma {Guid.NewGuid():N}"[..30];
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Companies.Add(Company.Create(existingName));
            await db.SaveChangesAsync(Ct);
        }

        var duplicate = Company.Create(existingName);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Companies.Add(duplicate);

            // The unique name index rejects the insert; the audit record was in the same transaction.
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        }

        Assert.DoesNotContain(await AllRecordsAsync(factory), a => a.EntityId == duplicate.Id.ToString());
    }

    [Fact]
    public async Task Platform_admin_filters_by_company_entity_and_istanbul_day_and_pages_newest_first()
    {
        var platform = await PlatformAdminClientAsync(factory);
        var admin = await CompanyAdminAsync(factory);
        var before = (await AdminAuditAsync(platform, $"&companyId={admin.CompanyId}")).TotalCount;
        var busType = await CreateBusTypeAsync(admin.Client);
        await CreateBusAsync(admin.Client, busType.Id);
        await CreateBusAsync(admin.Client, busType.Id);
        var today = TurkeyTime.ToLocalDate(factory.Clock.UtcNow);
        var total = before + 3;

        var companyOnly = await AdminAuditAsync(platform, $"&companyId={admin.CompanyId}");
        Assert.Equal(total, companyOnly.TotalCount);
        Assert.Equal(companyOnly.Items.Select(i => i.Id).OrderDescending(), companyOnly.Items.Select(i => i.Id));
        Assert.All(companyOnly.Items, i => Assert.Equal((admin.CompanyId, true), (i.CompanyId!.Value, i.CompanyName is not null)));

        Assert.Equal(2, (await AdminAuditAsync(platform, $"&companyId={admin.CompanyId}&entity=Bus")).TotalCount);
        Assert.Equal(total, (await AdminAuditAsync(platform, $"&companyId={admin.CompanyId}&dateFrom={today:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}")).TotalCount);
        Assert.Equal(0, (await AdminAuditAsync(platform, $"&companyId={admin.CompanyId}&dateFrom={today.AddDays(1):yyyy-MM-dd}")).TotalCount);
        Assert.Equal(0, (await AdminAuditAsync(platform, $"&companyId={admin.CompanyId}&dateTo={today.AddDays(-1):yyyy-MM-dd}")).TotalCount);

        var first = await GetAsync<Contracts.Common.PagedResult<AuditLogDto>>(platform, $"/api/admin/audit-logs?companyId={admin.CompanyId}&size=2&page=1");
        var second = await GetAsync<Contracts.Common.PagedResult<AuditLogDto>>(platform, $"/api/admin/audit-logs?companyId={admin.CompanyId}&size=2&page=2");
        Assert.Equal((2, 2, total), (first.Items.Count, second.Items.Count, second.TotalCount));
        Assert.True(first.Items[^1].Id > second.Items[0].Id);
    }

    [Theory]
    [InlineData("dateFrom=2027-01-05&dateTo=2027-01-04")]
    [InlineData("size=101")]
    [InlineData("page=0")]
    [InlineData("entity=Payment")]
    public async Task Invalid_queries_are_400(string query)
    {
        var admin = await CompanyAdminAsync(factory);

        var response = await admin.Client.GetAsync($"/api/company/audit-logs?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Only_admins_may_read_the_audit_log()
    {
        var passenger = await PassengerAsync(factory);
        var companyAdmin = await CompanyAdminAsync(factory);
        var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await passenger.Client.GetAsync("/api/company/audit-logs", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await passenger.Client.GetAsync("/api/admin/audit-logs", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await companyAdmin.Client.GetAsync("/api/admin/audit-logs", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/company/audit-logs", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/audit-logs", Ct)).StatusCode);

        // There is no way to change or delete records over HTTP either.
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await companyAdmin.Client.DeleteAsync("/api/company/audit-logs", Ct)).StatusCode);
    }

    private static string Reason(AuditLogDto refund, List<AuditLogDto> all) =>
        (refund.Changes.FirstOrDefault(c => c.Property == "Reason")
            ?? all.First(r => r.EntityId == refund.EntityId && r.Action == AuditNames.Created).Change("Reason")).NewValue!;

    private static async Task PutBusTypeAsync(HttpClient client, Guid id, SaveBusTypeRequest request)
    {
        var response = await client.PutAsJsonAsync($"/api/company/bus-types/{id}", request, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
