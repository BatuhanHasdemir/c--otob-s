using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Trips;

namespace BusTicket.Application.Trips;

public sealed class ConnectingTripSearchOptions
{
    public int MinimumTransferMinutes { get; set; } = 30;

    /// <summary>
    /// The longest wait at the transfer city: a minute short of a day after the shortest one (phase 20, 2nd round).
    /// Trips are timed to the minute, so the window holds each minute of the day once: a trip that leaves the transfer
    /// city every day is always caught, the next day if it leaves too soon after the arrival, and never twice. Many
    /// trips reach a hub in the evening while its regional lines leave in the morning (İstanbul → Ankara arrives at
    /// 21:30, Ankara → Kırşehir leaves at 10:00), and a six-hour limit hid such routes from the search altogether.
    /// </summary>
    public int MaximumTransferMinutes { get; set; } = 30 + 1439;

    public const int CandidateLimit = 2_000;
    public const int CombinationLimit = 10_000;

    internal static AppException LimitExceeded() =>
        AppException.BusinessRule(ConnectingTripErrors.SearchLimit, "Connecting trip search limit exceeded.");
}
