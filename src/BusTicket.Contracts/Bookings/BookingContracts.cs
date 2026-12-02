using System.ComponentModel.DataAnnotations;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;

namespace BusTicket.Contracts.Bookings;

public enum BookingStatusDto
{
    PendingPayment,
    Confirmed,
    Failed,
}

public enum TicketStatusDto
{
    Active,
    CancelledByPassenger,
    CancelledByCompany,
}

public enum RefundStatusDto
{
    Pending,
    Succeeded,
    Failed,
}

public enum RefundReasonDto
{
    PassengerCancellation,
    TripCancellation,
    Compensation,
}

public sealed record PassengerRequest(
    [Range(1, 99)] int SeatNumber,
    [Required, StringLength(ContractLimits.PersonNameMaxLength, MinimumLength = ContractLimits.PersonNameMinLength)] string FullName,
    [Required] GenderDto? Gender);

/// <summary>
/// Body of <c>POST /api/bookings</c> (the <c>Idempotency-Key</c> header is required as well).
/// <c>PaymentToken</c> is a simulator token such as <c>tok_success</c>; there are no card numbers.
/// </summary>
public sealed record CreateBookingRequest(
    [Required] Guid? TripId,
    [Required, MinLength(1), MaxLength(ContractLimits.MaxPassengersPerBooking)] IReadOnlyList<PassengerRequest> Passengers,
    [Required, StringLength(ContractLimits.PaymentTokenMaxLength)] string PaymentToken) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var duplicates = Passengers.GroupBy(p => p.SeatNumber).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
        {
            yield return new ValidationResult(
                $"Each seat can be booked once per request (repeated: {string.Join(", ", duplicates)}).", [nameof(Passengers)]);
        }

        if (Passengers.Any(p => p.FullName is not null && p.FullName.Trim().Length < 2))
        {
            yield return new ValidationResult("Every passenger name needs at least two characters.", [nameof(Passengers)]);
        }
    }
}

public sealed record BookingTripDto(
    Guid TripId,
    string CompanyName,
    string OriginCityName,
    string DestinationCityName,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    TripStatusDto Status);

/// <summary>The refund of a cancelled ticket. A cancellation with a 0 % rate has no refund.</summary>
public sealed record TicketRefundDto(decimal Amount, int RatePercent, RefundReasonDto Reason, RefundStatusDto Status);

public sealed record TicketDto(
    Guid TicketId,
    int SeatNumber,
    string PassengerName,
    GenderDto PassengerGender,
    decimal Price,
    TicketStatusDto Status,
    DateTime? CancelledAtUtc,
    TicketRefundDto? Refund);

/// <summary><c>Pnr</c> and tickets exist only once the booking is confirmed.</summary>
public sealed record BookingDto(
    Guid BookingId,
    string? Pnr,
    BookingStatusDto Status,
    decimal TotalAmount,
    DateTime CreatedAtUtc,
    DateTime? ConfirmedAtUtc,
    BookingTripDto Trip,
    IReadOnlyList<TicketDto> Tickets);
