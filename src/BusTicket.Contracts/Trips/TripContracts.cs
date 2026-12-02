using System.ComponentModel.DataAnnotations;
using BusTicket.Contracts.Common;

namespace BusTicket.Contracts.Trips;

public enum TripStatusDto
{
    Scheduled,
    Cancelled,
}

public sealed record CityDto(int Id, string Name, int PlateCode);

// ---------------------------------------------------------------- Public search and seat map

/// <summary>Query of <c>GET /api/trips</c>. <c>Date</c> is a Europe/Istanbul calendar day.</summary>
public sealed class TripSearchQuery : IValidatableObject
{
    [Required, Range(1, 81)]
    public int? OriginCityId { get; init; }

    [Required, Range(1, 81)]
    public int? DestinationCityId { get; init; }

    [Required]
    public DateOnly? Date { get; init; }

    [Range(1, 10_000)]
    public int Page { get; init; } = 1;

    [Range(1, 50)]
    public int Size { get; init; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OriginCityId is not null && OriginCityId == DestinationCityId)
        {
            yield return new ValidationResult(
                "Origin and destination must be different cities.", [nameof(DestinationCityId)]);
        }
    }
}

/// <summary>A bookable trip. Times are UTC; the client shows them in Europe/Istanbul.</summary>
public sealed record TripSummaryDto(
    Guid TripId,
    string CompanyName,
    int OriginCityId,
    string OriginCityName,
    int DestinationCityId,
    string DestinationCityName,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    decimal Price,
    int AvailableSeatCount,
    int TotalSeatCount);

public enum SeatAvailability
{
    Available,
    Unavailable,
}

/// <summary>
/// A seat on the public seat map. No personal data: only whether it is taken and, if so, the
/// occupant's gender. <c>RestrictedToGender</c> is set on an available seat whose neighbour is taken:
/// only a passenger of that gender may buy it (the adjacent-seat rule, evaluated by the server).
/// </summary>
public sealed record SeatMapSeatDto(
    int SeatNumber,
    int Row,
    int Column,
    int? AdjacentSeatNumber,
    SeatAvailability Status,
    GenderDto? OccupantGender,
    GenderDto? RestrictedToGender);

public sealed record SeatMapDto(TripSummaryDto Trip, IReadOnlyList<SeatMapSeatDto> Seats);

// ---------------------------------------------------------------- Company trip management

/// <summary>Create or fully replace one trip. Departure is a Europe/Istanbul date and time ("HH:mm").</summary>
public sealed record SaveTripRequest(
    [Required, Range(1, 81)] int? OriginCityId,
    [Required, Range(1, 81)] int? DestinationCityId,
    [Required] Guid? BusId,
    [Required] DateOnly? DepartureDate,
    [Required, RegularExpression(TripRequestFormats.LocalTimePattern, ErrorMessage = "Use HH:mm (00:00-23:59).")]
    string LocalDepartureTime,
    [Required, Range(TripRequestFormats.MinDurationMinutes, TripRequestFormats.MaxDurationMinutes)] int? DurationMinutes,
    [Required, Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal? Price);

/// <summary>PLAN.md §5.5: the same trip on the selected weekdays between two dates (all or nothing).</summary>
public sealed record CreateTripsBulkRequest(
    [Required, Range(1, 81)] int? OriginCityId,
    [Required, Range(1, 81)] int? DestinationCityId,
    [Required] Guid? BusId,
    [Required, RegularExpression(TripRequestFormats.LocalTimePattern, ErrorMessage = "Use HH:mm (00:00-23:59).")]
    string LocalDepartureTime,
    [Required, Range(TripRequestFormats.MinDurationMinutes, TripRequestFormats.MaxDurationMinutes)] int? DurationMinutes,
    [Required, MinLength(1), MaxLength(7)] IReadOnlyList<DayOfWeek> DaysOfWeek,
    [Required] DateOnly? DateFrom,
    [Required] DateOnly? DateTo,
    [Required, Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal? Price);

/// <summary>Input formats and limits (mirrors the domain's <c>TripSchedule</c> limits, which are authoritative).</summary>
public static class TripRequestFormats
{
    public const string LocalTimePattern = "^([01][0-9]|2[0-3]):[0-5][0-9]$";
    public const int MinDurationMinutes = 10;
    public const int MaxDurationMinutes = 48 * 60;
}

public sealed record CompanyTripDto(
    Guid Id,
    int OriginCityId,
    string OriginCityName,
    int DestinationCityId,
    string DestinationCityName,
    Guid BusId,
    string BusPlateNumber,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    decimal Price,
    TripStatusDto Status,
    int TotalSeatCount,
    int TakenSeatCount);

public sealed record BulkCreateTripsResultDto(int CreatedCount, IReadOnlyList<CompanyTripDto> Trips);

/// <summary>Query of <c>GET /api/company/trips</c>. Dates are Europe/Istanbul calendar days (inclusive).</summary>
public sealed class CompanyTripQuery
{
    public DateOnly? DateFrom { get; init; }

    public DateOnly? DateTo { get; init; }

    [Range(1, 10_000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int Size { get; init; } = 20;
}
