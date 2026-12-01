using BusTicket.Application.Contracts.Common;
using BusTicket.Application.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;

namespace BusTicket.Application.Trips;

/// <summary>Explicit domain → contract enum mapping (no reliance on matching numeric values).</summary>
internal static class ContractMapping
{
    public static GenderDto ToDto(this Gender gender) => gender switch
    {
        Gender.Male => GenderDto.Male,
        Gender.Female => GenderDto.Female,
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null),
    };

    public static TripStatusDto ToDto(this TripStatus status) => status switch
    {
        TripStatus.Scheduled => TripStatusDto.Scheduled,
        TripStatus.Cancelled => TripStatusDto.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
