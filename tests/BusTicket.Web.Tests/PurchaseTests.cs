using System.Net;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Purchase;

namespace BusTicket.Web.Tests;

public sealed class SeatSelectionTests
{
    private static readonly Guid TripId = Guid.Parse("01a236ff-e1ec-757d-a73f-306ae881322f");

    // Row 1: seat 1 alone; seats 2-3 neighbours (2 taken by a woman, so 3 is women-only).
    // Row 2: seat 4 alone; seats 5-6 neighbours, both free.
    private static SeatMapDto Map(params SeatMapSeatDto[] overrides)
    {
        var seats = new Dictionary<int, SeatMapSeatDto>
        {
            [1] = Free(1, 1, 1, null),
            [2] = new(2, 1, 3, 3, SeatAvailability.Unavailable, GenderDto.Female, null),
            [3] = Free(3, 1, 4, 2) with { RestrictedToGender = GenderDto.Female },
            [4] = Free(4, 2, 1, null),
            [5] = Free(5, 2, 3, 6),
            [6] = Free(6, 2, 4, 5),
        };
        foreach (var seat in overrides)
        {
            seats[seat.SeatNumber] = seat;
        }

        var trip = new TripSummaryDto(
            TripId, "Anadolu Ekspres", 6, "Ankara", 34, "İstanbul",
            new DateTime(2026, 12, 3, 5, 30, 0, DateTimeKind.Utc), new DateTime(2026, 12, 3, 11, 0, 0, DateTimeKind.Utc),
            650m, null, 5, 6);
        return new SeatMapDto(trip, seats.Values.OrderBy(s => s.SeatNumber).ToList());
    }

    private static SeatMapSeatDto Free(int number, int row, int column, int? neighbour) =>
        new(number, row, column, neighbour, SeatAvailability.Available, null, null);

    [Fact]
    public void Toggling_adds_in_seat_order_and_removes()
    {
        var selection = new SeatSelection(Map());

        Assert.Equal(ToggleResult.Added, selection.Toggle(5));
        Assert.Equal(ToggleResult.Added, selection.Toggle(1));
        Assert.Equal([1, 5], selection.Passengers.Select(p => p.SeatNumber));
        Assert.Equal(1300m, selection.Total);

        Assert.Equal(ToggleResult.Removed, selection.Toggle(1));
        Assert.Equal([5], selection.Passengers.Select(p => p.SeatNumber));
    }

    [Fact]
    public void Taken_or_unknown_seats_cannot_be_selected()
    {
        var selection = new SeatSelection(Map());

        Assert.Equal(ToggleResult.Unavailable, selection.Toggle(2));
        Assert.Equal(ToggleResult.Unavailable, selection.Toggle(42));
        Assert.Empty(selection.Passengers);
    }

    [Fact]
    public void At_most_five_seats_per_purchase()
    {
        var seats = Enumerable.Range(1, 7).Select(n => Free(n, n, 1, null)).ToArray();
        var selection = new SeatSelection(Map(seats));

        for (var seat = 1; seat <= ContractLimits.MaxPassengersPerBooking; seat++)
        {
            Assert.Equal(ToggleResult.Added, selection.Toggle(seat));
        }

        Assert.Equal(ToggleResult.LimitReached, selection.Toggle(6));
        Assert.True(selection.IsFull);
    }

    [Fact]
    public void A_restricted_seat_presets_and_locks_the_gender()
    {
        var selection = new SeatSelection(Map());
        selection.Toggle(3);

        var passenger = Assert.Single(selection.Passengers);
        Assert.Equal(GenderDto.Female, passenger.RequiredGender);
        Assert.Equal(GenderDto.Female, passenger.Gender);
        Assert.True(passenger.Allows(GenderDto.Female));
        Assert.False(passenger.Allows(GenderDto.Male));
    }

    [Fact]
    public void Problems_list_missing_names_missing_genders_and_rule_violations()
    {
        var selection = new SeatSelection(Map());
        Assert.Equal(["En az bir koltuk seçin."], selection.Problems());

        selection.Toggle(3);
        selection.Toggle(5);
        selection.Passengers[0].FullName = " A ";
        selection.Passengers[0].Gender = GenderDto.Male;

        var problems = selection.Problems();

        Assert.Contains(problems, p => p.StartsWith("Koltuk 3: yolcu adı", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("Koltuk 3: yan koltukta kadın yolcu", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("Koltuk 5: yolcu adı", StringComparison.Ordinal));
        Assert.Contains("Koltuk 5: cinsiyet seçin.", problems);

        selection.Passengers[0].FullName = "Zeynep Arslan";
        selection.Passengers[0].Gender = GenderDto.Female;
        selection.Passengers[1].FullName = "Can Arslan";
        selection.Passengers[1].Gender = GenderDto.Male;
        Assert.Empty(selection.Problems());
    }

    [Fact]
    public void Two_free_neighbours_in_the_same_purchase_have_no_restriction()
    {
        var selection = new SeatSelection(Map());
        selection.Toggle(5);
        selection.Toggle(6);
        selection.Passengers[0].FullName = "Zeynep Arslan";
        selection.Passengers[0].Gender = GenderDto.Female;
        selection.Passengers[1].FullName = "Can Arslan";
        selection.Passengers[1].Gender = GenderDto.Male;

        Assert.Empty(selection.Problems());
    }

    [Fact]
    public void Reload_drops_seats_taken_meanwhile_and_picks_up_new_restrictions()
    {
        var selection = new SeatSelection(Map());
        selection.Toggle(5);
        selection.Toggle(6);
        selection.Passengers[1].FullName = "Can Arslan";

        // Meanwhile someone else bought seat 5 for a man: 5 leaves the selection and 6 becomes men-only.
        var dropped = selection.Reload(Map(
            new SeatMapSeatDto(5, 2, 3, 6, SeatAvailability.Unavailable, GenderDto.Male, null),
            Free(6, 2, 4, 5) with { RestrictedToGender = GenderDto.Male }));

        Assert.Equal([5], dropped);
        var kept = Assert.Single(selection.Passengers);
        Assert.Equal(6, kept.SeatNumber);
        Assert.Equal("Can Arslan", kept.FullName);
        Assert.Equal(GenderDto.Male, kept.RequiredGender);
    }

    [Fact]
    public void Request_carries_trimmed_names_and_the_payment_token()
    {
        var selection = new SeatSelection(Map());
        selection.Toggle(3);
        selection.Passengers[0].FullName = "  Zeynep Arslan ";

        var request = selection.ToRequest("tok_declined");

        Assert.Equal(TripId, request.TripId);
        Assert.Equal("tok_declined", request.PaymentToken);
        var passenger = Assert.Single(request.Passengers);
        Assert.Equal(new PassengerRequest(3, "Zeynep Arslan", GenderDto.Female), passenger);
    }

    [Theory]
    [InlineData(1, "seat--free", "Koltuk 1: boş", true)]
    [InlineData(2, "seat--taken-female", "Koltuk 2: dolu (kadın yolcu)", false)]
    [InlineData(3, "seat--only-female", "Koltuk 3: boş, yalnızca kadın yolcu (erkek yolcu için seçilemez)", true)]
    public void Seats_are_described_for_the_map(int seatNumber, string cssClass, string label, bool clickable)
    {
        var selection = new SeatSelection(Map());

        var view = selection.Describe(selection.Map.Seats.Single(s => s.SeatNumber == seatNumber));

        Assert.Equal(new SeatView(cssClass, label, clickable, false), view);
    }

    [Fact]
    public void Selected_seats_are_described_as_selected()
    {
        var selection = new SeatSelection(Map());
        selection.Toggle(3);

        var view = selection.Describe(selection.Map.Seats.Single(s => s.SeatNumber == 3));

        Assert.Equal(new SeatView("seat--selected", "Koltuk 3: seçili", true, true), view);
    }
}

public sealed class PurchaseAttemptTests
{
    private static CreateBookingRequest Request(string name = "Zeynep Arslan", string token = "tok_success") =>
        new(Guid.Parse("01a236ff-e1ec-757d-a73f-306ae881322f"), [new PassengerRequest(3, name, GenderDto.Female)], token);

    private static ApiException Api(HttpStatusCode status, string? code = null) => new(status, code, null, [], [], new Dictionary<string, string[]>());

    [Fact]
    public void Retrying_the_same_request_reuses_the_key()
    {
        var attempt = new PurchaseAttempt();

        var first = attempt.KeyFor(Request());
        var again = attempt.KeyFor(Request());

        Assert.Equal(first, again);
        Assert.InRange(first.Length, ContractLimits.IdempotencyKeyMinLength, ContractLimits.IdempotencyKeyMaxLength);
    }

    [Fact]
    public void A_changed_request_gets_a_new_key()
    {
        var attempt = new PurchaseAttempt();

        var first = attempt.KeyFor(Request());

        Assert.NotEqual(first, attempt.KeyFor(Request(name: "Elif Arslan")));
        Assert.NotEqual(first, attempt.KeyFor(Request(token: "tok_declined")));
    }

    public static TheoryData<Exception> UnknownOutcomes => new()
    {
        new HttpRequestException("network"),
        new TaskCanceledException("timeout"),
        Api(HttpStatusCode.InternalServerError, ErrorCodes.InternalError),
        Api(HttpStatusCode.Conflict, ErrorCodes.RequestInProgress),
    };

    [Theory]
    [MemberData(nameof(UnknownOutcomes))]
    public void After_an_unknown_outcome_the_retry_keeps_the_key(Exception failure)
    {
        var attempt = new PurchaseAttempt();
        var first = attempt.KeyFor(Request());

        attempt.Complete(failure);

        Assert.Equal(first, attempt.KeyFor(Request()));
    }

    public static TheoryData<Exception> DefiniteAnswers => new()
    {
        Api(HttpStatusCode.PaymentRequired, ErrorCodes.PaymentDeclined),
        Api(HttpStatusCode.BadGateway, ErrorCodes.PaymentGatewayError),
        Api(HttpStatusCode.Conflict, ErrorCodes.SeatUnavailable),
        Api(HttpStatusCode.UnprocessableEntity, ErrorCodes.GenderRuleViolation),
    };

    [Theory]
    [MemberData(nameof(DefiniteAnswers))]
    public void After_a_definite_answer_the_next_purchase_gets_a_new_key(Exception failure)
    {
        var attempt = new PurchaseAttempt();
        var first = attempt.KeyFor(Request());

        attempt.Complete(failure);

        Assert.NotEqual(first, attempt.KeyFor(Request()));
    }

    [Fact]
    public void After_a_success_the_next_purchase_gets_a_new_key()
    {
        var attempt = new PurchaseAttempt();
        var first = attempt.KeyFor(Request());

        attempt.Complete();

        Assert.NotEqual(first, attempt.KeyFor(Request()));
    }

    [Fact]
    public void Test_cards_are_the_simulator_tokens()
    {
        Assert.Equal(
            ["tok_success", "tok_declined", "tok_insufficient_funds", "tok_gateway_error"],
            TestCards.All.Select(c => c.Token));
    }
}
