using BusTicket.Application.Contracts.Bookings;
using BusTicket.Application.Contracts.Common;
using BusTicket.Application.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;

namespace BusTicket.Application.Common;

/// <summary>Explicit domain ↔ contract enum mapping (no reliance on matching numeric values).</summary>
internal static class ContractMapping
{
    public static GenderDto ToDto(this Gender gender) => gender switch
    {
        Gender.Male => GenderDto.Male,
        Gender.Female => GenderDto.Female,
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null),
    };

    public static Gender ToDomain(this GenderDto gender) => gender switch
    {
        GenderDto.Male => Gender.Male,
        GenderDto.Female => Gender.Female,
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null),
    };

    public static TripStatusDto ToDto(this TripStatus status) => status switch
    {
        TripStatus.Scheduled => TripStatusDto.Scheduled,
        TripStatus.Cancelled => TripStatusDto.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    public static BookingStatusDto ToDto(this BookingStatus status) => status switch
    {
        BookingStatus.PendingPayment => BookingStatusDto.PendingPayment,
        BookingStatus.Confirmed => BookingStatusDto.Confirmed,
        BookingStatus.Failed => BookingStatusDto.Failed,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    public static TicketStatusDto ToDto(this TicketStatus status) => status switch
    {
        TicketStatus.Active => TicketStatusDto.Active,
        TicketStatus.CancelledByPassenger => TicketStatusDto.CancelledByPassenger,
        TicketStatus.CancelledByCompany => TicketStatusDto.CancelledByCompany,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
