using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

/// <summary>
/// How a connecting journey is drawn (phase 19): the two companies' colours on its line, the "+1" beside a time on a
/// later day, and the colour of a connecting purchase's state.
/// </summary>
public sealed class JourneyViewTests
{
    // 08:00 in Istanbul (UTC+3) on Tuesday 15 December 2026.
    private static readonly DateTime Morning = new(2026, 12, 15, 5, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_first_leg_takes_the_first_company_s_colour_and_the_second_leg_the_second_s()
    {
        // Phase 18 gave the demo companies these colours: Anadolu Ekspres rose, Karadeniz Hatları coral.
        Assert.Equal("--tone:var(--hue-rose);--tone-2:var(--hue-coral)",
            JourneyView.ToneStyle("Anadolu Ekspres", "Karadeniz Hatları"));
        Assert.Equal("--tone:var(--hue-coral);--tone-2:var(--hue-rose)",
            JourneyView.ToneStyle("Karadeniz Hatları", "Anadolu Ekspres"));
    }

    [Theory]
    [InlineData("Ege Yıldızı Turizm", "Metro")]
    [InlineData("Metro", "Ege Yıldızı Turizm")]
    [InlineData("", "a")]
    public void A_company_has_the_same_colour_on_a_journey_as_on_its_own_trips(string first, string second)
    {
        // CompanyMark.ToneStyle colours a single trip's row, badge and strip: "--tone:var(--hue-…)".
        var style = JourneyView.ToneStyle(first, second);

        Assert.Equal(
            $"{CompanyMark.ToneStyle(first)};{CompanyMark.ToneStyle(second).Replace("--tone:", "--tone-2:", StringComparison.Ordinal)}",
            style);
    }

    [Fact]
    public void Both_legs_of_one_company_share_its_colour()
    {
        var colour = CompanyMark.Colour("Metro");

        Assert.Equal($"--tone:var(--hue-{colour});--tone-2:var(--hue-{colour})", JourneyView.ToneStyle("Metro", "Metro"));
    }

    [Fact]
    public void A_time_on_the_day_of_departure_gets_no_plus()
    {
        var first = Leg(Morning, Morning.AddHours(5));

        Assert.Equal(0, JourneyView.DaysAfterStart(first, first.ArrivalUtc));
        Assert.Equal(0, JourneyView.DaysAfterStart(first, Morning.AddHours(15))); // 23:00 in Istanbul
    }

    [Fact]
    public void Days_are_counted_in_Turkey_time()
    {
        // 20:00 in Istanbul, then 02:30 the next morning there: still 15 December in UTC, yet one day later for the
        // passenger.
        var evening = new DateTime(2026, 12, 15, 17, 0, 0, DateTimeKind.Utc);
        var first = Leg(evening, new DateTime(2026, 12, 15, 23, 30, 0, DateTimeKind.Utc));

        Assert.Equal(1, JourneyView.DaysAfterStart(first, first.ArrivalUtc));
        Assert.Equal(2, JourneyView.DaysAfterStart(first, evening.AddDays(2)));
    }

    [Fact]
    public void A_search_result_s_leg_keeps_its_company_cities_and_times()
    {
        var dto = new ConnectingTripLegDto(Guid.NewGuid(), "Anadolu Ekspres", 35, "İzmir", 6, "Ankara",
            Morning, Morning.AddHours(5), 600m, 17);

        Assert.Equal(new JourneyLeg("Anadolu Ekspres", "İzmir", "Ankara", Morning, Morning.AddHours(5)), JourneyLeg.From(dto));
    }

    [Fact]
    public void A_checkout_leg_comes_from_its_seat_map_s_trip()
    {
        var trip = new TripSummaryDto(Guid.NewGuid(), "Karadeniz Hatları", 6, "Ankara", 61, "Trabzon",
            Morning.AddHours(6), Morning.AddHours(12), 650m, null, 20, 40);

        Assert.Equal(new JourneyLeg("Karadeniz Hatları", "Ankara", "Trabzon", Morning.AddHours(6), Morning.AddHours(12)),
            JourneyLeg.From(trip));
    }

    [Fact]
    public void A_purchase_with_both_bookings_confirmed_is_green()
    {
        Assert.Equal("ok", JourneyView.StateTone(Purchase("Confirmed")));
    }

    [Fact]
    public void A_confirmed_state_without_both_tickets_is_still_open()
    {
        // JourneyDisplay.Status calls this "Sonuç bekleniyor": the bookings have not arrived yet.
        Assert.Equal("warn", JourneyView.StateTone(Purchase("Confirmed", booked: false)));
    }

    [Theory]
    [InlineData("Pending", "Unrecorded", "warn")]
    [InlineData("Pending", "Succeeded", "warn")]
    [InlineData("Pending", "Declined", "bad")]
    [InlineData("CompensationPending", "Succeeded", "warn")]
    [InlineData("Declined", "Declined", "bad")]
    [InlineData("Expired", "Unrecorded", "bad")]
    [InlineData("Compensated", "Succeeded", "bad")]
    [InlineData("CompensationFailed", "Succeeded", "bad")]
    [InlineData("SomethingNew", "Succeeded", "warn")]
    public void An_open_purchase_is_amber_and_one_that_ended_without_tickets_is_red(string state, string payment, string tone)
    {
        Assert.Equal(tone, JourneyView.StateTone(Purchase(state, payment, booked: false)));
    }

    private static JourneyLeg Leg(DateTime departureUtc, DateTime arrivalUtc) =>
        new("Anadolu Ekspres", "İzmir", "Ankara", departureUtc, arrivalUtc);

    private static ConnectingPurchaseDto Purchase(string state, string payment = "Succeeded", bool booked = true)
    {
        ConnectingPurchaseLegDto PurchaseLeg(int n)
        {
            var departure = Morning.AddHours(6 * (n - 1));
            var trip = new ReviewedLeg(Guid.NewGuid(), n, n + 1, departure, departure.AddHours(5), 400m);
            var booking = new BookingDto(Guid.NewGuid(), $"ABC00{n}", BookingStatusDto.Confirmed, 400m, Morning, Morning,
                new BookingTripDto(trip.TripId, $"Firma {n}", "A", "B", trip.DepartureUtc, trip.ArrivalUtc, TripStatusDto.Scheduled),
                [new TicketDto(Guid.NewGuid(), n, "Ada Test", GenderDto.Female, 400m, TicketStatusDto.Active, null, null)]);
            return new ConnectingPurchaseLegDto(n, booking.BookingId, Guid.NewGuid(), $"Firma {n}", trip, booked ? booking : null);
        }

        return new ConnectingPurchaseDto(Guid.NewGuid(), Morning, Morning.AddMinutes(10), state, null, 800m, payment, "None",
            [PurchaseLeg(1), PurchaseLeg(2)]);
    }
}
