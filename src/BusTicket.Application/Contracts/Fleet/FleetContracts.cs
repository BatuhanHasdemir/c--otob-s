using System.ComponentModel.DataAnnotations;

namespace BusTicket.Application.Contracts.Fleet;

/// <summary>A template seat. The aisle is an empty column; neighbours sit in the same row, in neighbouring columns.</summary>
public sealed record SeatDto(
    [Range(1, 99)] int SeatNumber,
    [Range(1, 30)] int Row,
    [Range(1, 9)] int Column,
    [Range(1, 99)] int? AdjacentSeatNumber);

/// <summary>Create or fully replace a bus type (name and the whole seat layout).</summary>
public sealed record SaveBusTypeRequest(
    [Required, StringLength(50, MinimumLength = 2)] string Name,
    [Required, MinLength(1), MaxLength(80)] IReadOnlyList<SeatDto> Seats);

public sealed record BusTypeSummaryDto(Guid Id, string Name, int SeatCount, int BusCount);

public sealed record BusTypeDto(Guid Id, string Name, IReadOnlyList<SeatDto> Seats);

public sealed record CreateBusRequest(
    [Required, StringLength(16, MinimumLength = 4)] string PlateNumber,
    [Required] Guid? BusTypeId);

/// <summary>Nullable fields are required: a missing value must not silently become false or an empty id.</summary>
public sealed record UpdateBusRequest(
    [Required, StringLength(16, MinimumLength = 4)] string PlateNumber,
    [Required] Guid? BusTypeId,
    [Required] bool? IsActive);

/// <summary><c>PlateNumber</c> is formatted for display ("34 ABC 123").</summary>
public sealed record BusDto(Guid Id, string PlateNumber, Guid BusTypeId, string BusTypeName, int SeatCount, bool IsActive);
