using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Purchase;

namespace BusTicket.Web.Ui;

/// <summary>One leg of a connecting journey as <c>Components/JourneyLine.razor</c> draws it (phase 19).</summary>
public sealed record JourneyLeg(string Company, string Origin, string Destination, DateTime DepartureUtc, DateTime ArrivalUtc)
{
    /// <summary>A leg of a connecting search result.</summary>
    public static JourneyLeg From(ConnectingTripLegDto leg) =>
        new(leg.CompanyName, leg.OriginCityName, leg.DestinationCityName, leg.DepartureUtc, leg.ArrivalUtc);

    /// <summary>A leg of the checkout, from its seat map's trip.</summary>
    public static JourneyLeg From(TripSummaryDto trip) =>
        new(trip.CompanyName, trip.OriginCityName, trip.DestinationCityName, trip.DepartureUtc, trip.ArrivalUtc);
}

/// <summary>
/// How a connecting journey looks (phase 19): its two companies' colours on one route line, and the colour of a
/// connecting purchase's state.
/// </summary>
public static class JourneyView
{
    /// <summary>
    /// The inline style that gives a row, strip or block its two tones: the first company's colour as <c>--tone</c>, the
    /// second's as <c>--tone-2</c>. Each is one of the six trip colours, picked from the name as for a single trip
    /// (<see cref="CompanyMark.Colour"/>), so a company looks the same on every page.
    /// </summary>
    public static string ToneStyle(string firstCompany, string secondCompany) =>
        $"--tone:var(--hue-{CompanyMark.Colour(firstCompany)});--tone-2:var(--hue-{CompanyMark.Colour(secondCompany)})";

    /// <summary>
    /// Calendar days (Turkey time) between the journey's first departure and a later moment of it: the line writes a
    /// "+1" beside a time on the next day, as the route line of a single trip does for its arrival.
    /// </summary>
    public static int DaysAfterStart(JourneyLeg first, DateTime utc) => Display.DaysLater(first.DepartureUtc, utc);

    /// <summary>
    /// "ok" (green) for a purchase whose two bookings are confirmed, "bad" (red) for one that ended without tickets, and
    /// "warn" (amber) while it is still open or its state is not known yet. The sentence itself comes from
    /// <see cref="JourneyDisplay.Status"/>; this only colours it.
    /// </summary>
    public static string StateTone(ConnectingPurchaseDto purchase) => purchase.State switch
    {
        "Confirmed" when JourneyDisplay.Confirmed(purchase) => "ok",
        "Pending" when purchase.PaymentStatus == "Declined" => "bad",
        "Declined" or "Expired" or "Compensated" or "CompensationFailed" => "bad",
        _ => "warn",
    };
}
