using BusTicket.Contracts.Common;

namespace BusTicket.Contracts.Bookings;

public sealed record ReviewedLeg(Guid TripId, int OriginCityId, int DestinationCityId,
    DateTime DepartureUtc, DateTime ArrivalUtc, decimal UnitPrice);

public sealed record ConnectingPassengerRequest(string FullName, GenderDto Gender, int FirstSeat, int SecondSeat);

public sealed record ConnectingReservationRequest(ReviewedLeg FirstLeg, ReviewedLeg SecondLeg,
    IReadOnlyList<ConnectingPassengerRequest> Passengers);
