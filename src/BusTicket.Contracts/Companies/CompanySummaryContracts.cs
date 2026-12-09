using BusTicket.Contracts.Fleet;
using BusTicket.Contracts.Trips;

namespace BusTicket.Contracts.Companies;

/// <summary>
/// <c>GET /api/company/summary</c>: the first screen of the company panel. Every figure is computed by the server for
/// the caller's own company. Days are Europe/Istanbul calendar days; <see cref="Today"/> is the day they start from.
/// </summary>
public sealed record CompanySummaryDto(
    string CompanyName,
    DateOnly Today,
    CompanyUpcomingWeekDto UpcomingWeek,
    CompanySalesDto LastSevenDays,
    IReadOnlyList<CompanyTripDto> Departures,
    int DepartureCount,
    CompanyAttentionDto Attention)
{
    /// <summary>
    /// The trips still to depart today and tomorrow, soonest first: at most this many are listed
    /// (<see cref="DepartureCount"/> has all). Cancelled ones stay in the list, marked by their status.
    /// </summary>
    public const int MaxDepartures = 20;
}

/// <summary>
/// Trips departing today and in the six days after it. Cancelled trips are only counted, never in the seats;
/// sold seats are the taken ones (sold or, for the few seconds of a payment, pending).
/// </summary>
public sealed record CompanyUpcomingWeekDto(
    int TripCount,
    int SeatCount,
    int SoldSeatCount,
    int OccupancyPercent,
    int CancelledTripCount);

/// <summary>
/// Today and the six days before it: tickets of the purchases confirmed in that time, and the ticket refunds paid back
/// in that time (whenever the ticket was bought). <see cref="NetAmount"/> is the difference. A refund the payment
/// provider refused is not paid back; it is counted in <see cref="FailedRefundCount"/>.
/// </summary>
public sealed record CompanySalesDto(
    int SoldTicketCount,
    decimal SalesAmount,
    int RefundedTicketCount,
    decimal RefundedAmount,
    decimal NetAmount,
    int FailedRefundCount);

/// <summary>
/// What the company may want to act on: trips that need sales, cancelled trips that have not departed yet and
/// inactive buses. The lists are short (at most <see cref="MaxItems"/>, soonest first); the counts have all.
/// A trip needs sales when it departs within <see cref="DepartingSoonHours"/> hours and is less than
/// <see cref="LowOccupancyPercent"/> % full.
/// </summary>
public sealed record CompanyAttentionDto(
    IReadOnlyList<CompanyTripDto> LowOccupancyTrips,
    int LowOccupancyTripCount,
    IReadOnlyList<CompanyTripDto> CancelledTrips,
    int CancelledTripCount,
    IReadOnlyList<BusDto> InactiveBuses,
    int InactiveBusCount,
    int ActiveBusCount,
    int LowOccupancyPercent,
    int DepartingSoonHours)
{
    public const int MaxItems = 5;
}
