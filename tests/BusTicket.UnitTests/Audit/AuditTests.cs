using System.ComponentModel.DataAnnotations;
using BusTicket.Application.Audit;
using BusTicket.Application.Auth;
using BusTicket.Contracts.Audit;
using BusTicket.Domain.Audit;

namespace BusTicket.UnitTests.Audit;

public sealed class AuditLogRecordTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_record_keeps_what_it_was_given()
    {
        var userId = Guid.NewGuid();
        var companyId = Guid.NewGuid();

        var log = AuditLog.Record(Now, userId, companyId, "Updated", "Trip", "abc", """{"Status":{}}""", "10.0.0.1");

        Assert.Equal(
            (Now, (Guid?)userId, (Guid?)companyId, "Updated", "Trip", "abc", """{"Status":{}}""", (string?)"10.0.0.1"),
            (log.OccurredAtUtc, log.UserId, log.CompanyId, log.Action, log.EntityName, log.EntityId, log.ChangesJson, log.IpAddress));
    }

    [Fact]
    public void Times_must_be_utc()
    {
        Assert.Throws<ArgumentException>(() =>
            AuditLog.Record(DateTime.SpecifyKind(Now, DateTimeKind.Local), null, null, "Created", "Trip", "1", "{}", null));
    }

    [Theory]
    [InlineData("", "Trip", "1", "{}")]
    [InlineData("Created", " ", "1", "{}")]
    [InlineData("Created", "Trip", "", "{}")]
    [InlineData("Created", "Trip", "1", "")]
    [InlineData("Created", "Trip", "1234567890123456789012345678901234567890X", "{}")]
    public void Action_entity_id_and_changes_are_required(string action, string entity, string id, string changes)
    {
        Assert.Throws<ArgumentException>(() => AuditLog.Record(Now, null, null, action, entity, id, changes, null));
    }

    [Fact]
    public void An_overlong_address_is_cut_and_a_blank_one_is_dropped()
    {
        Assert.Equal(AuditLog.IpAddressMaxLength, AuditLog.Record(Now, null, null, "Created", "Trip", "1", "{}", new string('a', 60)).IpAddress!.Length);
        Assert.Null(AuditLog.Record(Now, null, null, "Created", "Trip", "1", "{}", " ").IpAddress);
    }
}

public sealed class AuditLogMappingTests
{
    private static readonly Guid CompanyA = Guid.NewGuid();
    private static readonly Guid CompanyB = Guid.NewGuid();

    private static AuthUser User(string role, Guid? companyId = null) =>
        new(Guid.NewGuid(), $"{role.ToLowerInvariant()}@example.test", "Ad Soyad", role, companyId);

    [Fact]
    public void Changes_are_read_as_invariant_text_in_stored_order()
    {
        var changes = AuditLogMapping.ParseChanges(
            """{"Price":{"old":650.00,"new":700.5},"Status":{"old":"Scheduled","new":"Cancelled"},"IsActive":{"new":false},"Pnr":{"old":null,"new":"ABC234"}}""");

        Assert.Equal(
            [
                new AuditChangeDto("Price", "650.00", "700.5"),
                new AuditChangeDto("Status", "Scheduled", "Cancelled"),
                new AuditChangeDto("IsActive", null, "false"),
                new AuditChangeDto("Pnr", null, "ABC234"),
            ],
            changes);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    public void No_changes_or_an_unexpected_shape_reads_as_empty(string json)
    {
        Assert.Empty(AuditLogMapping.ParseChanges(json));
    }

    [Fact]
    public void Without_a_user_the_actor_is_the_system_or_an_anonymous_request()
    {
        Assert.Equal(new AuditActorDto(AuditActorKindDto.System, null, null), AuditLogMapping.Actor(null, null, null, AuditViewer.Platform));
        Assert.Equal(new AuditActorDto(AuditActorKindDto.Anonymous, null, null), AuditLogMapping.Actor(null, "10.0.0.1", null, AuditViewer.Platform));
    }

    [Fact]
    public void Passengers_are_never_named_and_only_the_platform_admin_sees_their_id()
    {
        var passenger = User(Roles.Passenger);

        Assert.Equal(
            new AuditActorDto(AuditActorKindDto.Passenger, passenger.Id, null),
            AuditLogMapping.Actor(passenger.Id, null, passenger, AuditViewer.Platform));
        Assert.Equal(
            new AuditActorDto(AuditActorKindDto.Passenger, null, null),
            AuditLogMapping.Actor(passenger.Id, null, passenger, new AuditViewer(CompanyA)));
    }

    [Fact]
    public void A_company_admin_is_named_to_their_own_company_and_the_platform_admin_only()
    {
        var admin = User(Roles.CompanyAdmin, CompanyA);

        Assert.Equal(admin.Email, AuditLogMapping.Actor(admin.Id, null, admin, AuditViewer.Platform).Email);
        Assert.Equal(
            new AuditActorDto(AuditActorKindDto.CompanyAdmin, admin.Id, admin.Email),
            AuditLogMapping.Actor(admin.Id, null, admin, new AuditViewer(CompanyA)));
        Assert.Equal(
            new AuditActorDto(AuditActorKindDto.CompanyAdmin, null, null),
            AuditLogMapping.Actor(admin.Id, null, admin, new AuditViewer(CompanyB)));
    }

    [Fact]
    public void A_platform_admin_is_named_only_to_platform_admins()
    {
        var platformAdmin = User(Roles.PlatformAdmin);

        Assert.Equal(platformAdmin.Email, AuditLogMapping.Actor(platformAdmin.Id, null, platformAdmin, AuditViewer.Platform).Email);
        Assert.Equal(
            new AuditActorDto(AuditActorKindDto.PlatformAdmin, null, null),
            AuditLogMapping.Actor(platformAdmin.Id, null, platformAdmin, new AuditViewer(CompanyA)));
    }

    [Fact]
    public void A_user_that_no_longer_exists_is_unknown()
    {
        var id = Guid.NewGuid();

        Assert.Equal(new AuditActorDto(AuditActorKindDto.Unknown, id, null), AuditLogMapping.Actor(id, null, null, AuditViewer.Platform));
        Assert.Equal(new AuditActorDto(AuditActorKindDto.Unknown, null, null), AuditLogMapping.Actor(id, null, null, new AuditViewer(CompanyA)));
    }

    [Fact]
    public void Bus_plates_are_shown_formatted_and_other_values_as_stored()
    {
        IReadOnlyList<AuditChangeDto> changes = [new("PlateNumber", "34ABC123", "06DGR241"), new("IsActive", "true", "false")];

        Assert.Equal(
            [new AuditChangeDto("PlateNumber", "34 ABC 123", "06 DGR 241"), new AuditChangeDto("IsActive", "true", "false")],
            AuditLogMapping.ForDisplay("Bus", changes));
        Assert.Same(changes, AuditLogMapping.ForDisplay("Company", changes));
    }

    [Fact]
    public void Entity_ids_are_matched_in_their_stored_form()
    {
        var id = Guid.NewGuid();

        Assert.Equal(id.ToString(), AuditLogMapping.NormalizeEntityId($" {id.ToString().ToUpperInvariant()} "));
        Assert.Equal("not-a-guid", AuditLogMapping.NormalizeEntityId("not-a-guid"));
    }
}

public sealed class AuditLogQueryTests
{
    private static List<ValidationResult> Validate(AuditLogQuery query)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(query, new ValidationContext(query), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void Every_audited_entity_is_a_valid_filter()
    {
        Assert.All(AuditNames.Entities, entity => Assert.Empty(Validate(new AuditLogQuery { Entity = entity })));
    }

    [Theory]
    [InlineData("Payment")]
    [InlineData("trip")]
    public void Other_entity_names_are_rejected(string entity)
    {
        Assert.Contains(Validate(new AuditLogQuery { Entity = entity }), r => r.MemberNames.Contains(nameof(AuditLogQuery.Entity)));
    }

    [Fact]
    public void The_day_range_must_not_be_reversed()
    {
        var day = new DateOnly(2026, 12, 2);

        Assert.Empty(Validate(new AuditLogQuery { DateFrom = day, DateTo = day }));
        Assert.Contains(
            Validate(new AuditLogQuery { DateFrom = day.AddDays(1), DateTo = day }),
            r => r.MemberNames.Contains(nameof(AuditLogQuery.DateTo)));
    }
}
