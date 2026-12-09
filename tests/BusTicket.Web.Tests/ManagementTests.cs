using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Fleet;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Auth;
using BusTicket.Web.Layout;
using BusTicket.Web.Management;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public sealed class TripFormTests
{
    private static readonly CityDto Istanbul = new(34, "İstanbul", 34);
    private static readonly CityDto Ankara = new(6, "Ankara", 6);
    private static readonly IReadOnlyList<CityDto> Cities = [Ankara, Istanbul];
    private static readonly Guid BusId = Guid.NewGuid();

    private static CompanyTripDto Trip(DateTime departureUtc) =>
        new(Guid.NewGuid(), 34, "İstanbul", 6, "Ankara", BusId, "34 ABC 123", departureUtc, departureUtc.AddMinutes(330), 650m,
            null, TripStatusDto.Scheduled, 39, 0);

    private static List<ValidationResult> Validate(object form)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void An_existing_trip_is_edited_in_turkey_time_and_saved_back_unchanged()
    {
        var trip = Trip(new DateTime(2026, 12, 5, 6, 30, 0, DateTimeKind.Utc));

        var form = TripForm.FromTrip(trip, Cities);

        Assert.Equal(
            (Istanbul, Ankara, (DateTime?)new DateTime(2026, 12, 5), (TimeSpan?)new TimeSpan(9, 30, 0), 5, 30),
            (form.Origin, form.Destination, form.DepartureDate, form.DepartureTime, form.DurationHours, form.DurationMinutes));
        Assert.Equal(
            new SaveTripRequest(34, 6, BusId, new DateOnly(2026, 12, 5), "09:30", 330, 650m),
            form.ToRequest());
    }

    [Fact]
    public void A_late_evening_utc_departure_is_the_next_day_in_turkey()
    {
        var form = TripForm.FromTrip(Trip(new DateTime(2026, 12, 5, 22, 15, 0, DateTimeKind.Utc)), Cities);

        Assert.Equal(new DateOnly(2026, 12, 6), form.ToRequest().DepartureDate);
        Assert.Equal("01:15", form.ToRequest().LocalDepartureTime);
    }

    [Fact]
    public void Same_cities_and_an_impossible_duration_are_refused_before_sending()
    {
        var form = TripForm.FromTrip(Trip(new DateTime(2026, 12, 5, 6, 30, 0, DateTimeKind.Utc)), Cities);
        form.Destination = Istanbul;
        form.DurationHours = 0;
        form.DurationMinutes = 5;

        var results = Validate(form);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TripForm.Destination)));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TripForm.DurationHours)));
    }

    [Fact]
    public void A_discounted_trip_keeps_its_undiscounted_price_when_edited()
    {
        var trip = Trip(new DateTime(2026, 12, 5, 6, 30, 0, DateTimeKind.Utc)) with { Price = 590m, ListPrice = 650m };

        var form = TripForm.FromTrip(trip, Cities);

        Assert.Equal(650m, form.ListPrice);
        Assert.Equal((590m, (decimal?)650m), (form.ToRequest().Price, form.ToRequest().ListPrice));
        Assert.Empty(Validate(form));

        form.ListPrice = null;
        Assert.Null(form.ToRequest().ListPrice);
    }

    [Theory]
    [InlineData(650)]
    [InlineData(600)]
    public void An_undiscounted_price_not_above_the_price_is_refused_before_sending(decimal listPrice)
    {
        var form = TripForm.FromTrip(Trip(new DateTime(2026, 12, 5, 6, 30, 0, DateTimeKind.Utc)), Cities);
        form.ListPrice = listPrice;

        var result = Assert.Single(Validate(form));

        Assert.Equal([nameof(TripForm.ListPrice)], result.MemberNames);
        Assert.Equal("İndirimsiz fiyat, satış fiyatından yüksek olmalı.", result.ErrorMessage);
    }

    [Fact]
    public void A_bulk_schedule_counts_its_days_and_sends_them_monday_first()
    {
        // 7–13 December 2026 is Monday to Sunday.
        var form = new BulkTripForm
        {
            Origin = Istanbul,
            Destination = Ankara,
            BusId = BusId,
            DepartureTime = new TimeSpan(23, 45, 0),
            DurationHours = 6,
            Price = 700m,
            DateFrom = new DateTime(2026, 12, 7),
            DateTo = new DateTime(2026, 12, 20),
        };
        form.Days.Clear();
        form.Days.Add(DayOfWeek.Sunday);
        form.Days.Add(DayOfWeek.Wednesday);

        var request = form.ToRequest();

        Assert.Empty(Validate(form));
        Assert.Equal(4, form.MatchingDayCount());
        Assert.Equal([DayOfWeek.Wednesday, DayOfWeek.Sunday], request.DaysOfWeek);
        Assert.Equal(
            new CreateTripsBulkRequest(
                34, 6, BusId, "23:45", 360, request.DaysOfWeek, new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 20), 700m),
            request);
    }

    [Fact]
    public void A_bulk_schedule_needs_a_day_and_a_forward_range()
    {
        // Cross-field rules run once every field is filled in (like Blazor's DataAnnotationsValidator).
        var form = new BulkTripForm
        {
            Origin = Istanbul,
            Destination = Ankara,
            BusId = BusId,
            DepartureTime = new TimeSpan(9, 0, 0),
            Price = 700m,
            DateFrom = new DateTime(2026, 12, 10),
            DateTo = new DateTime(2026, 12, 9),
        };
        form.Days.Clear();

        var results = Validate(form);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(BulkTripForm.Days)));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(BulkTripForm.DateTo)));
        Assert.Equal(0, form.MatchingDayCount());
    }

    [Fact]
    public void Day_names_are_turkish()
    {
        Assert.Equal(["Pazartesi", "Pazar"], new[] { DayOfWeek.Monday, DayOfWeek.Sunday }.Select(BulkTripForm.DayName));
    }
}

public sealed class CompanyTripRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);

    private static CompanyTripDto Trip(int hoursFromNow = 24, int taken = 0, TripStatusDto status = TripStatusDto.Scheduled) =>
        new(Guid.NewGuid(), 34, "İstanbul", 6, "Ankara", Guid.NewGuid(), "34 ABC 123", Now.AddHours(hoursFromNow),
            Now.AddHours(hoursFromNow + 5), 650m, null, status, 39, taken);

    [Fact]
    public void Only_an_unsold_upcoming_trip_can_be_edited_or_deleted()
    {
        Assert.True(CompanyTripRules.CanEditOrDelete(Trip(), Now));
        Assert.False(CompanyTripRules.CanEditOrDelete(Trip(taken: 1), Now));
        Assert.False(CompanyTripRules.CanEditOrDelete(Trip(hoursFromNow: -1), Now));
        Assert.False(CompanyTripRules.CanEditOrDelete(Trip(status: TripStatusDto.Cancelled), Now));
    }

    [Fact]
    public void A_sold_trip_can_still_be_cancelled_until_it_departs()
    {
        Assert.True(CompanyTripRules.CanCancel(Trip(taken: 5), Now));
        Assert.False(CompanyTripRules.CanCancel(Trip(hoursFromNow: 0), Now));
        Assert.False(CompanyTripRules.CanCancel(Trip(status: TripStatusDto.Cancelled), Now));
    }

    [Fact]
    public void The_status_reads_as_planned_departed_or_cancelled()
    {
        Assert.Equal("Planlandı", CompanyTripRules.Status(Trip(), Now));
        Assert.Equal("Kalktı", CompanyTripRules.Status(Trip(hoursFromNow: -2), Now));
        Assert.Equal("İptal edildi", CompanyTripRules.Status(Trip(hoursFromNow: -2, status: TripStatusDto.Cancelled), Now));
    }

    [Fact]
    public void The_confirmation_says_what_happens_to_sold_tickets()
    {
        Assert.Contains("Satılmış 3 biletin tamamı", CompanyTripRules.CancelConfirmation(Trip(taken: 3)));
        Assert.Contains("satılmış bilet yok", CompanyTripRules.CancelConfirmation(Trip()));
    }

    [Fact]
    public void The_outcome_reports_refunds_and_failures()
    {
        var trip = Trip(status: TripStatusDto.Cancelled);

        Assert.Equal("Sefer iptal edildi.", CompanyTripRules.CancelledMessage(new TripCancellationDto(trip, 0, 0m, 0)));
        Assert.Equal(
            "Sefer iptal edildi. 3 bilet iptal edildi, ₺1.300,00 iade edildi. 1 iade yapılamadı; kayıtlardan takip edin.",
            CompanyTripRules.CancelledMessage(new TripCancellationDto(trip, 3, 1300m, 1)));
    }
}

public sealed class AuditTextTests
{
    private static readonly Guid BusId = Guid.Parse("01936d6e-7c2a-7b4e-9f00-0123456789ab");

    private static readonly AuditLookup Lookup = new(
        new Dictionary<int, string> { [34] = "İstanbul" },
        new Dictionary<Guid, string> { [BusId] = "34 ABC 123" });

    private static AuditLogDto Log(string entity, string entityId, string? label, DateTime? time = null) =>
        new(1, DateTime.UtcNow, AuditNames.Updated, entity, entityId, label, time, null, null,
            new AuditActorDto(AuditActorKindDto.System, null, null), null, []);

    [Fact]
    public void Every_entity_and_action_has_a_turkish_name()
    {
        string[] actions =
        [
            AuditNames.Created, AuditNames.Updated, AuditNames.Deleted, AuditNames.RefreshTokenReuseDetected,
            AuditNames.AccountLockedOut,
        ];

        Assert.All(AuditNames.Entities, e => Assert.NotEqual(e, AuditText.Entity(e)));
        Assert.All(actions, a => Assert.NotEqual(a, AuditText.Action(a)));
    }

    [Theory]
    [InlineData("Name")]
    [InlineData("IsActive")]
    [InlineData("PlateNumber")]
    [InlineData("BusTypeId")]
    [InlineData("BusId")]
    [InlineData("OriginCityId")]
    [InlineData("DestinationCityId")]
    [InlineData("DepartureUtc")]
    [InlineData("ArrivalUtc")]
    [InlineData("Price")]
    [InlineData("Status")]
    [InlineData("Pnr")]
    [InlineData("TripId")]
    [InlineData("TotalAmount")]
    [InlineData("ConfirmedAtUtc")]
    [InlineData("FailureCode")]
    [InlineData("BookingId")]
    [InlineData("SeatNumber")]
    [InlineData("CancelledAtUtc")]
    [InlineData("PaymentId")]
    [InlineData("TicketId")]
    [InlineData("Amount")]
    [InlineData("RatePercent")]
    [InlineData("Reason")]
    [InlineData("CompanyId")]
    [InlineData(AuditNames.SeatCountProperty)]
    [InlineData(AuditNames.SeatLayoutProperty)]
    [InlineData(AuditNames.RoleProperty)]
    public void Every_property_the_server_records_has_a_turkish_name(string property)
    {
        Assert.NotEqual(property, AuditText.Property(property));
    }

    [Theory]
    [InlineData("Trip", "Price", "650.00", "₺650,00")]
    [InlineData("Refund", "Amount", "1300", "₺1.300,00")]
    [InlineData("Refund", "RatePercent", "90", "%90")]
    [InlineData("Trip", "DepartureUtc", "2026-12-02T22:00:00.0000000Z", "3 Aralık 2026 01:00")]
    [InlineData("Trip", "Status", "Cancelled", "İptal edildi")]
    [InlineData("Ticket", "Status", "CancelledByCompany", "Firma iptal etti")]
    [InlineData("Refund", "Status", "Failed", "İade yapılamadı")]
    [InlineData("Refund", "Reason", "TripCancellation", "Sefer iptali")]
    [InlineData("Bus", "IsActive", "false", "Pasif")]
    [InlineData("User", "Role", "CompanyAdmin", "Firma yöneticisi")]
    [InlineData("Trip", "OriginCityId", "34", "İstanbul")]
    [InlineData("Trip", "OriginCityId", "35", "35")]
    [InlineData("Trip", "BusId", "01936d6e-7c2a-7b4e-9f00-0123456789ab", "34 ABC 123")]
    [InlineData("Ticket", "BookingId", "01936d6e-0000-7b4e-9f00-0123456789ab", "#456789ab")]
    [InlineData("Booking", "FailureCode", "payment_declined", "payment_declined")]
    [InlineData("Trip", "Price", null, "—")]
    [InlineData("BusType", AuditNames.SeatLayoutProperty, "1:1.1 2:1.3-3 3:1.4-2 4:2.1", "2 sıra, 4 sütun, 1 çift")]
    [InlineData("BusType", AuditNames.SeatLayoutProperty, "not a layout", "not a layout")]
    public void Values_read_as_names_turkish_dates_money_and_statuses(string entity, string property, string? raw, string expected)
    {
        Assert.Equal(expected, AuditText.Value(entity, property, raw, Lookup));
    }

    [Fact]
    public void The_actor_shows_an_email_or_a_short_id_when_the_server_sent_one()
    {
        var id = Guid.Parse("01936d6e-7c2a-7b4e-9f00-0123456789ab");

        Assert.Equal(("Sistem", (string?)null), AuditText.Actor(new AuditActorDto(AuditActorKindDto.System, null, null)));
        Assert.Equal(("Yolcu", (string?)"#456789ab"), AuditText.Actor(new AuditActorDto(AuditActorKindDto.Passenger, id, null)));
        Assert.Equal(
            ("Firma yöneticisi", (string?)"admin@firma.test"),
            AuditText.Actor(new AuditActorDto(AuditActorKindDto.CompanyAdmin, id, "admin@firma.test")));
    }

    [Fact]
    public void The_subject_is_the_label_with_a_trips_departure_or_a_short_id()
    {
        var id = "01936d6e-7c2a-7b4e-9f00-0123456789ab";

        Assert.Equal(
            "İstanbul → Ankara, 3 Aralık 2026 01:00",
            AuditText.Subject(Log(AuditNames.Trip, id, "İstanbul → Ankara", new DateTime(2026, 12, 2, 22, 0, 0, DateTimeKind.Utc))));
        Assert.Equal("ABC234", AuditText.Subject(Log(AuditNames.Booking, id, "ABC234")));
        Assert.Equal("#456789ab", AuditText.Subject(Log(AuditNames.User, id, null)));
    }

    [Fact]
    public void Records_made_at_the_same_moment_have_different_short_ids()
    {
        // Version 7 ids made in the same millisecond share their first characters (the timestamp).
        var now = DateTimeOffset.UtcNow;

        Assert.NotEqual(
            AuditText.ShortId(Guid.CreateVersion7(now).ToString()),
            AuditText.ShortId(Guid.CreateVersion7(now).ToString()));
    }

    [Fact]
    public void Security_events_stand_out()
    {
        Assert.Equal(AuditTone.Security, AuditText.Tone(AuditNames.AccountLockedOut));
        Assert.Equal(AuditTone.Deleted, AuditText.Tone(AuditNames.Deleted));
    }
}

public sealed class QueryStringTests
{
    [Fact]
    public void Empty_values_are_left_out_and_the_rest_escaped()
    {
        Assert.Equal(
            "api/x?a=1&c=%C5%9Fu%20bu",
            QueryString.Build("api/x", ("a", "1"), ("b", null), ("c", " şu bu "), ("d", " ")));
        Assert.Equal("api/x", QueryString.Build("api/x", ("a", null)));
    }

    [Fact]
    public void Days_and_numbers_are_invariant()
    {
        Assert.Equal("2026-12-05", QueryString.Day(new DateOnly(2026, 12, 5)));
        Assert.Null(QueryString.Day(null));
        Assert.Equal("1000", QueryString.Number(1000));
    }

    [Fact]
    public void The_audit_query_names_the_company_only_when_one_is_given()
    {
        var companyId = Guid.NewGuid();
        var query = new AuditLogQuery { DateFrom = new DateOnly(2026, 12, 1), Entity = AuditNames.Trip, Page = 2, Size = 50 };

        Assert.Equal(
            "api/company/audit-logs?dateFrom=2026-12-01&entity=Trip&page=2&size=50",
            BusTicketApi.AuditLogUrl("api/company/audit-logs", query, companyId: null));
        Assert.Equal(
            $"api/admin/audit-logs?dateFrom=2026-12-01&entity=Trip&companyId={companyId}&page=2&size=50",
            BusTicketApi.AuditLogUrl("api/admin/audit-logs", query, companyId));
    }
}

public sealed class PanelLinksTests
{
    [Theory]
    [InlineData("firma", "Özet")]
    [InlineData("/firma/", "Özet")]
    [InlineData("firma/seferler", "Seferler")]
    [InlineData("firma/seferler/yeni", "Seferler")]
    [InlineData("firma/otobusler", "Otobüsler")]
    [InlineData("firma/otobus-tipleri/0193", "Otobüs tipleri")]
    [InlineData("firma/kayitlar?kayit=Trip&id=1", "İşlem kayıtları")]
    [InlineData("biletlerim", null)]
    public void The_current_section_is_the_one_whose_path_contains_the_page(string path, string? expected)
    {
        Assert.Equal(expected, PanelLinks.Current(PanelLinks.Company, path)?.Text);
    }

    [Theory]
    [InlineData(JwtClaims.CompanyAdminRole, "firma")]
    [InlineData(JwtClaims.PlatformAdminRole, "yonetim/firmalar")]
    [InlineData(JwtClaims.PassengerRole, "")]
    [InlineData(null, "")]
    public void The_logo_leads_an_admin_to_their_panel_and_everyone_else_home(string? role, string expected)
    {
        var claims = role is null ? [] : new[] { new Claim(JwtClaims.Role, role) };
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, role is null ? null : JwtClaims.AuthenticationType,
            JwtClaims.Name, JwtClaims.Role));

        Assert.Equal(expected, PanelLinks.HomeFor(user));
    }
}

public sealed class CompanyOverviewTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);

    private static CompanyTripDto Trip(DateTime departureUtc, int taken = 0, int total = 12) =>
        new(Guid.NewGuid(), 34, "İstanbul", 6, "Ankara", Guid.NewGuid(), "34 ABC 123", departureUtc, departureUtc.AddHours(6), 650m,
            null, TripStatusDto.Scheduled, total, taken);

    private static CompanyAttentionDto Attention(int low = 0, int cancelled = 0, int inactive = 0) =>
        new([], low, [], cancelled, [], inactive, 3, 30, 48);

    [Fact]
    public void Departures_are_grouped_by_turkey_day_with_today_and_tomorrow_named()
    {
        // 22:30 UTC on the 9th is 01:30 on the 10th in Turkey: tomorrow, not today.
        var late = Trip(new DateTime(2026, 12, 9, 22, 30, 0, DateTimeKind.Utc));
        var morning = Trip(new DateTime(2026, 12, 9, 5, 0, 0, DateTimeKind.Utc));
        var evening = Trip(new DateTime(2026, 12, 9, 17, 0, 0, DateTimeKind.Utc));

        var days = CompanyOverview.ByDay([late, evening, morning], Today);

        Assert.Equal(
            [("Bugün", new DateOnly(2026, 12, 9)), ("Yarın", new DateOnly(2026, 12, 10))],
            days.Select(d => (d.Label, d.Day)));
        Assert.Equal([morning.Id, evening.Id], days[0].Trips.Select(t => t.Id));
        Assert.Equal("12 Aralık Cumartesi", CompanyOverview.DayLabel(new DateOnly(2026, 12, 12), Today));
    }

    [Theory]
    [InlineData(0, 12, 0)]
    [InlineData(3, 24, 13)]
    [InlineData(199, 200, 99)] // only a full trip shows a full bar
    [InlineData(12, 12, 100)]
    [InlineData(0, 0, 0)]
    public void Fill_matches_the_server_rounding(int taken, int total, int expected) =>
        Assert.Equal(expected, CompanyOverview.FillPercent(taken, total));

    [Theory]
    [InlineData(29, FillTone.Low)]
    [InlineData(30, FillTone.Filling)]
    [InlineData(79, FillTone.Filling)]
    [InlineData(80, FillTone.High)]
    public void The_bar_turns_amber_below_the_servers_line_and_green_when_nearly_full(int percent, FillTone expected) =>
        Assert.Equal(expected, CompanyOverview.Tone(percent, lowBelowPercent: 30));

    [Fact]
    public void Texts_name_the_rule_and_what_is_left_out()
    {
        Assert.Equal("48 saat içinde kalkacak, doluluğu %30 altında", CompanyOverview.NeedsSalesRule(Attention()));
        Assert.Equal("3 / 12 koltuk dolu", CompanyOverview.SeatsTaken(3, 12));
        Assert.Equal("2 sefer daha", CompanyOverview.More(5, 7, "sefer"));
        Assert.Null(CompanyOverview.More(5, 5, "sefer"));
    }

    [Fact]
    public void Attention_is_clear_only_when_nothing_is_counted()
    {
        Assert.True(CompanyOverview.AllClear(Attention()));
        Assert.False(CompanyOverview.AllClear(Attention(low: 1)));
        Assert.False(CompanyOverview.AllClear(Attention(cancelled: 1)));
        Assert.False(CompanyOverview.AllClear(Attention(inactive: 1)));
    }
}

public sealed class CitySearchTests
{
    private static readonly IReadOnlyList<CityDto> Cities =
        [new(6, "Ankara", 6), new(34, "İstanbul", 34), new(17, "Çanakkale", 17), new(16, "Bursa", 16)];

    [Fact]
    public void Names_starting_with_the_text_come_first_and_turkish_letters_are_optional()
    {
        Assert.Equal(["Bursa", "İstanbul"], CitySearch.Filter(Cities, "bu").Select(c => c.Name));
        Assert.Equal(["Çanakkale"], CitySearch.Filter(Cities, "canak").Select(c => c.Name));
        Assert.Equal(["İstanbul"], CitySearch.Filter(Cities, "ISTAN").Select(c => c.Name));
        Assert.Equal(4, CitySearch.Filter(Cities, " ").Count);
    }
}

public sealed class ManagementApiTests
{
    private static readonly Guid Id = Guid.Parse("01936d6e-7c2a-7b4e-9f00-0123456789ab");

    private static BusTicketApi Api(RecordingHandler handler) => new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") });

    [Fact]
    public async Task A_bus_type_is_sent_as_json_and_the_saved_one_read_back()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(
            HttpStatusCode.Created,
            $$"""{"id":"{{Id}}","name":"Travego","seats":[{"seatNumber":1,"row":1,"column":1,"adjacentSeatNumber":null}]}"""));

        var saved = await Api(handler).CreateBusTypeAsync(
            new SaveBusTypeRequest("Travego", [new SeatDto(1, 1, 1, null)]), TestContext.Current.CancellationToken);

        var sent = Assert.Single(handler.Sent);
        Assert.Equal((HttpMethod.Post, "https://api.test/api/company/bus-types", "application/json"), (sent.Method, sent.Uri!.ToString(), sent.MediaType));
        Assert.Equal("""{"name":"Travego","seats":[{"seatNumber":1,"row":1,"column":1,"adjacentSeatNumber":null}]}""", sent.Body);
        Assert.Equal(Id, saved.Id);
    }

    [Fact]
    public async Task Trips_are_listed_by_turkey_days_and_cancelled_without_a_body()
    {
        var handler = new RecordingHandler(
            _ => RecordingHandler.Json(HttpStatusCode.OK, """{"items":[],"page":1,"size":20,"totalCount":0}"""),
            _ => RecordingHandler.Json(
                HttpStatusCode.OK,
                $$"""{"trip":{"id":"{{Id}}","originCityId":34,"originCityName":"İstanbul","destinationCityId":6,"destinationCityName":"Ankara","busId":"{{Id}}","busPlateNumber":"34 ABC 123","departureUtc":"2026-12-05T06:30:00Z","arrivalUtc":"2026-12-05T12:00:00Z","price":650,"status":"Cancelled","totalSeatCount":39,"takenSeatCount":2},"cancelledTicketCount":2,"refundedAmount":1300,"failedRefundCount":0}"""));
        var api = Api(handler);

        await api.GetCompanyTripsAsync(new DateOnly(2026, 12, 5), null, 1, 20, TestContext.Current.CancellationToken);
        var result = await api.CancelTripAsync(Id, TestContext.Current.CancellationToken);

        Assert.Equal("https://api.test/api/company/trips?dateFrom=2026-12-05&page=1&size=20", handler.Sent[0].Uri!.ToString());
        Assert.Equal((HttpMethod.Post, $"https://api.test/api/company/trips/{Id}/cancel", (string?)null), (handler.Sent[1].Method, handler.Sent[1].Uri!.ToString(), handler.Sent[1].Body));
        Assert.Equal((TripStatusDto.Cancelled, 2, 1300m), (result.Trip.Status, result.CancelledTicketCount, result.RefundedAmount));
    }

    [Fact]
    public async Task An_admin_is_activated_and_deactivated_on_their_own_urls()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Status(HttpStatusCode.NoContent));
        var api = Api(handler);
        var companyId = Guid.NewGuid();

        await api.SetCompanyAdminActiveAsync(companyId, Id, active: false, TestContext.Current.CancellationToken);
        await api.SetCompanyAdminActiveAsync(companyId, Id, active: true, TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                $"https://api.test/api/admin/companies/{companyId}/admins/{Id}/deactivate",
                $"https://api.test/api/admin/companies/{companyId}/admins/{Id}/activate",
            ],
            handler.Sent.Select(s => s.Uri!.ToString()));
    }

    [Fact]
    public async Task The_company_summary_is_read_from_its_own_url()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(
            HttpStatusCode.OK,
            """
            {"companyName":"Anadolu","today":"2026-12-09",
             "upcomingWeek":{"tripCount":2,"seatCount":24,"soldSeatCount":3,"occupancyPercent":13,"cancelledTripCount":1},
             "lastSevenDays":{"soldTicketCount":3,"salesAmount":1500,"refundedTicketCount":1,"refundedAmount":450,"netAmount":1050,"failedRefundCount":2},
             "departures":[],"departureCount":0,
             "attention":{"lowOccupancyTrips":[],"lowOccupancyTripCount":0,"cancelledTrips":[],"cancelledTripCount":0,
                          "inactiveBuses":[],"inactiveBusCount":0,"activeBusCount":4,"lowOccupancyPercent":30,"departingSoonHours":48}}
            """));

        var summary = await Api(handler).GetCompanySummaryAsync(TestContext.Current.CancellationToken);

        Assert.Equal("https://api.test/api/company/summary", handler.Sent.Single().Uri!.ToString());
        Assert.Equal((new DateOnly(2026, 12, 9), 13, 1050m, 2), (summary.Today, summary.UpcomingWeek.OccupancyPercent, summary.LastSevenDays.NetAmount, summary.LastSevenDays.FailedRefundCount));
    }

    [Fact]
    public async Task A_refused_delete_surfaces_the_error_code()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(
            HttpStatusCode.Conflict, """{"status":409,"code":"bus_has_trips"}"""));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => Api(handler).DeleteBusAsync(Id, TestContext.Current.CancellationToken));

        Assert.Equal((HttpStatusCode.Conflict, "bus_has_trips"), (exception.Status, exception.Code));
        Assert.Equal(HttpMethod.Delete, handler.Sent.Single().Method);
    }

    [Fact]
    public async Task A_company_update_sends_the_name_and_the_active_flag()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(
            HttpStatusCode.OK, $$"""{"id":"{{Id}}","name":"Yeni Ad","isActive":false}"""));

        var company = await Api(handler).UpdateCompanyAsync(Id, new UpdateCompanyRequest("Yeni Ad", false), TestContext.Current.CancellationToken);

        Assert.Equal("""{"name":"Yeni Ad","isActive":false}""", handler.Sent.Single().Body);
        Assert.Equal(new CompanyDto(Id, "Yeni Ad", false), company);
    }
}
