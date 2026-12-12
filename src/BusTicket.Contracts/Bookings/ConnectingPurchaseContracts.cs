using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BusTicket.Contracts.Common;

namespace BusTicket.Contracts.Bookings;

public sealed record ReviewedLeg(Guid TripId, int OriginCityId, int DestinationCityId,
    DateTime DepartureUtc, DateTime ArrivalUtc, decimal UnitPrice);

public sealed record ConnectingPassengerRequest(string FullName, [property: JsonRequired] GenderDto Gender, int FirstSeat, int SecondSeat);

public sealed record ConnectingReservationRequest(ReviewedLeg FirstLeg, ReviewedLeg SecondLeg,
    IReadOnlyList<ConnectingPassengerRequest> Passengers);

public sealed record CreateConnectingPurchaseRequest(ReviewedLeg FirstLeg, ReviewedLeg SecondLeg,
    IReadOnlyList<ConnectingPassengerRequest> Passengers, [Required, StringLength(ContractLimits.PaymentTokenMaxLength)] string PaymentToken)
{
    public override string ToString() => nameof(CreateConnectingPurchaseRequest);
}

public sealed record ConnectingPurchaseSummary(Guid PurchaseId, DateTime CreatedUtc, DateTime ExpiresUtc, string State,
    string? FailureCode, decimal Total);
public sealed record ConnectingPurchaseLegDto(int Position, Guid BookingId, Guid CompanyId, string CompanyName,
    ReviewedLeg Trip, BookingDto? Booking);
public sealed record ConnectingPurchaseDto(Guid PurchaseId, DateTime CreatedUtc, DateTime ExpiresUtc, string State,
    string? FailureCode, decimal Total, string PaymentStatus, string RefundStatus, IReadOnlyList<ConnectingPurchaseLegDto> Legs);
