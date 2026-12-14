using System.ComponentModel.DataAnnotations;

namespace BusTicket.Contracts.Trips;

public sealed class ConnectingTripSearchQuery : IValidatableObject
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
        if (OriginCityId == DestinationCityId)
            yield return new("Choose different cities.", [nameof(DestinationCityId)]);
        if (Date == DateOnly.MaxValue)
            yield return new("Day end is out of range.", [nameof(Date)]);
    }
}

public sealed record ConnectingTripLegDto(
    Guid TripId, string CompanyName, int OriginCityId, string OriginCityName,
    int DestinationCityId, string DestinationCityName, DateTime DepartureUtc, DateTime ArrivalUtc,
    decimal PricePerPassenger, int AvailableSeatCount);

public sealed record ConnectingJourneyDto(
    ConnectingTripLegDto FirstLeg, ConnectingTripLegDto SecondLeg,
    int TransferWaitMinutes, int TotalDurationMinutes, decimal TotalPricePerPassenger);

public static class ConnectingTripErrors
{
    public const string SearchLimit = "connecting_search_limit";
}
