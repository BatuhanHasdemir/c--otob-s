using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Trips;

namespace BusTicket.Application.Trips;

public sealed class ConnectingTripSearchOptions
{
    public int MinimumTransferMinutes { get; set; } = 30;
    public int MaximumTransferMinutes { get; set; } = 360;

    public const int CandidateLimit = 2_000;
    public const int CombinationLimit = 10_000;

    internal static AppException LimitExceeded() =>
        AppException.BusinessRule(ConnectingTripErrors.SearchLimit, "Connecting trip search limit exceeded.");
}
