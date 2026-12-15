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

        // The last day has no next day to end at: its UTC range cannot be computed.
        if (Date == DateOnly.MaxValue)
        {
            yield return new ValidationResult("The day is out of range.", [nameof(Date)]);
        }
    }
}

/// <summary>
/// Query of <c>GET /api/trips/dates</c>: the Europe/Istanbul days <c>From</c> to <c>From + Days - 1</c>. Without
/// <c>From</c> the range starts today in Turkey.
/// </summary>
public sealed class TripDateQuery : IValidatableObject
{
    /// <summary>Bounds of <see cref="From"/>, so the day range always converts to UTC.</summary>
    public static readonly DateOnly EarliestFrom = new(2000, 1, 1);

    public static readonly DateOnly LatestFrom = new(2999, 12, 31);

    [Required, Range(1, 81)]
    public int? OriginCityId { get; init; }

    [Required, Range(1, 81)]
    public int? DestinationCityId { get; init; }

    public DateOnly? From { get; init; }

    [Range(1, ContractLimits.TripDatesMaxDays)]
    public int Days { get; init; } = ContractLimits.TripDatesDefaultDays;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OriginCityId is not null && OriginCityId == DestinationCityId)
        {
            yield return new ValidationResult(
                "Origin and destination must be different cities.", [nameof(DestinationCityId)]);
        }

        if (From is { } from && (from < EarliestFrom || from > LatestFrom))
        {
            yield return new ValidationResult(
                $"From must be between {EarliestFrom:yyyy-MM-dd} and {LatestFrom:yyyy-MM-dd}.", [nameof(From)]);
        }
    }
}

/// <summary>
/// A Europe/Istanbul day with bookable trips on the route: how many, the lowest fare among them and their free
/// seats in total (0: every trip that day is full). Days without trips are not listed, except (phase 20) a day without
/// a direct trip that has connecting journeys: its <c>Kind</c> is <see cref="JourneyKind.Connecting"/>,
/// <c>TripCount</c> counts the journeys, <c>LowestPrice</c> is the cheapest journey's fare for both trips and
/// <c>AvailableSeatCount</c> the most passengers one journey can still take (never 0: both trips of a journey have a
/// free seat).
/// </summary>
public sealed record TripDateDto(
    DateOnly Date, int TripCount, decimal LowestPrice, int AvailableSeatCount, JourneyKind Kind = JourneyKind.Direct);

/// <summary>
/// A bookable trip. Times are UTC; the client shows them in Europe/Istanbul. <c>ListPrice</c> is the undiscounted
/// price, shown struck through, or null when the trip is not discounted; tickets cost <c>Price</c>.
/// </summary>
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
    decimal? ListPrice,
    int AvailableSeatCount,
    int TotalSeatCount);

/// <summary>
/// An origin of <c>GET /api/trips/connections</c> and where the search can take a passenger from it.
/// <c>DestinationCityIds</c>: where its bookable trips go, on any future day and however full.
/// <c>ConnectingDestinationCityIds</c> (phase 20): the cities none of its trips go to that a connecting journey reaches,
/// two trips with a free seat each and a wait between them that the transfer window allows. Ids ascending.
/// </summary>
public sealed record RouteConnectionDto(
    int OriginCityId, IReadOnlyList<int> DestinationCityIds, IReadOnlyList<int> ConnectingDestinationCityIds);

/// <summary>Query of <c>GET /api/trips/routes</c>: where the origin's trips go this week.</summary>
public sealed class WeekRoutesQuery
{
    [Required, Range(1, 81)]
    public int? OriginCityId { get; init; }
}

/// <summary>Query of <c>GET /api/trips/offers</c>: the companies selling the route this week.</summary>
public sealed class WeekOffersQuery : IValidatableObject
{
    [Required, Range(1, 81)]
    public int? OriginCityId { get; init; }

    [Required, Range(1, 81)]
    public int? DestinationCityId { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OriginCityId is not null && OriginCityId == DestinationCityId)
        {
            yield return new ValidationResult(
                "Origin and destination must be different cities.", [nameof(DestinationCityId)]);
        }
    }
}

/// <summary>
/// The answer of the week endpoints: the Europe/Istanbul days <c>From</c> to <c>To</c> (inclusive; today and the
/// six days after it) and what they hold. Only bookable trips with at least one free seat count.
/// </summary>
public sealed record TripWeekDto<T>(DateOnly From, DateOnly To, IReadOnlyList<T> Items);

/// <summary>
/// A destination of the origin this week: its trips with a free seat, their free seats in total and the lowest
/// fare. <c>ListPrice</c> is the undiscounted price of the cheapest trip (null when that trip is not discounted);
/// <c>DiscountedTripCount</c> counts every discounted trip of the route. Cheapest first.
/// </summary>
public sealed record RouteOfferDto(
    int DestinationCityId,
    string DestinationCityName,
    int TripCount,
    int AvailableSeatCount,
    decimal LowestPrice,
    decimal? ListPrice,
    int DiscountedTripCount);

/// <summary>
/// A company's trips on the route this week, as one row of the price list: how many have a free seat, their free
/// seats, and the cheapest of them (its fare, undiscounted price if any, and departure). Cheapest first.
/// </summary>
public sealed record CompanyOfferDto(
    string CompanyName,
    int TripCount,
    int AvailableSeatCount,
    decimal LowestPrice,
    decimal? ListPrice,
    DateTime LowestPriceDepartureUtc,
    int DiscountedTripCount);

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

/// <summary>
/// Create or fully replace one trip. Departure is a Europe/Istanbul date and time ("HH:mm"). <c>ListPrice</c>, the
/// optional undiscounted price, must be higher than <c>Price</c>; leaving it out (or null) means no discount.
/// </summary>
public sealed record SaveTripRequest(
    [Required, Range(1, 81)] int? OriginCityId,
    [Required, Range(1, 81)] int? DestinationCityId,
    [Required] Guid? BusId,
    [Required] DateOnly? DepartureDate,
    [Required, RegularExpression(TripRequestFormats.LocalTimePattern, ErrorMessage = "Use HH:mm (00:00-23:59).")]
    string LocalDepartureTime,
    [Required, Range(TripRequestFormats.MinDurationMinutes, TripRequestFormats.MaxDurationMinutes)] int? DurationMinutes,
    [Required, Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal? Price,
    [Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal? ListPrice = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        TripRequestFormats.ValidateListPrice(Price, ListPrice);
}

/// <summary>
/// PLAN.md §5.5: the same trip on the selected weekdays between two dates (all or nothing), with the same optional
/// undiscounted price on every trip.
/// </summary>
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
    [Required, Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal? Price,
    [Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal? ListPrice = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        TripRequestFormats.ValidateListPrice(Price, ListPrice);
}

/// <summary>Input formats and limits (mirrors the domain's <c>TripSchedule</c> limits, which are authoritative).</summary>
public static class TripRequestFormats
{
    public const string LocalTimePattern = "^([01][0-9]|2[0-3]):[0-5][0-9]$";
    public const int MinDurationMinutes = 10;
    public const int MaxDurationMinutes = 48 * 60;

    /// <summary>An undiscounted price must be above the price it is shown next to.</summary>
    public static IEnumerable<ValidationResult> ValidateListPrice(decimal? price, decimal? listPrice)
    {
        if (price is { } sale && listPrice is { } list && list <= sale)
        {
            yield return new ValidationResult(
                "The undiscounted price must be higher than the price.", ["ListPrice"]);
        }
    }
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
    decimal? ListPrice,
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
