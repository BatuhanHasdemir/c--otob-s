using BusTicket.Application.Tickets;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;

namespace BusTicket.UnitTests.Tickets;

public sealed class RefundPolicyOptionsTests
{
    private static RefundPolicyOptions Options(params (double Hours, int Rate)[] tiers) => new()
    {
        Tiers = tiers.Select(t => new RefundTierOptions { HoursBeforeDeparture = t.Hours, RatePercent = t.Rate }).ToList(),
    };

    [Fact]
    public void The_shipped_schedule_is_valid_and_matches_the_default()
    {
        var options = Options((12, 90), (2, 50));

        Assert.True(new RefundPolicyOptionsValidator().Validate(null, options).Succeeded);
        Assert.Equal(RefundPolicy.Default.Tiers, options.ToPolicy().Tiers);
    }

    [Fact]
    public void Fractional_hours_are_allowed()
    {
        var policy = Options((0.5, 25)).ToPolicy();

        Assert.Equal(TimeSpan.FromMinutes(30), policy.Tiers.Single().MinTimeBeforeDeparture);
    }

    public static TheoryData<double, int> BrokenTiers => new()
    {
        { 0, 50 },
        { -3, 50 },
        { 12, 150 },
        { double.NaN, 50 },
        { double.PositiveInfinity, 50 },
        { double.NegativeInfinity, 50 },
        { 24 * 366, 50 },
    };

    [Theory]
    [MemberData(nameof(BrokenTiers))]
    public void Broken_tiers_fail_validation_instead_of_throwing(double hours, int rate)
    {
        var result = new RefundPolicyOptionsValidator().Validate(null, Options((hours, rate)));

        Assert.True(result.Failed);
    }

    [Fact]
    public void A_missing_schedule_fails_validation()
    {
        Assert.True(new RefundPolicyOptionsValidator().Validate(null, Options()).Failed);
    }

    [Fact]
    public void An_increasing_rate_fails_validation()
    {
        Assert.True(new RefundPolicyOptionsValidator().Validate(null, Options((12, 50), (2, 90))).Failed);
    }
}

public sealed class TicketQrPayloadTests
{
    [Fact]
    public void The_payload_carries_pnr_ticket_and_seat_but_no_personal_data()
    {
        var ticketId = Guid.Parse("01936d6e-7c2a-7b4e-9f00-0123456789ab");
        var document = new TicketDocument(
            "ABC234", ticketId, "Anadolu Turizm", "İstanbul", "Ankara",
            new DateTime(2027, 1, 4, 7, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 4, 13, 0, 0, DateTimeKind.Utc),
            12, "Ayşe Yılmaz", Gender.Female, 500m, new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

        Assert.Equal("BUSTICKET;PNR=ABC234;TICKET=01936d6e7c2a7b4e9f000123456789ab;SEAT=12", document.QrPayload);
        Assert.DoesNotContain("Ayşe", document.QrPayload, StringComparison.Ordinal);
    }
}
