using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Fleet;
using BusTicket.Domain.Fleet;
using Microsoft.EntityFrameworkCore;
using BusTicket.Contracts.Common;

namespace BusTicket.Application.Fleet;

/// <summary>Company admin use cases for bus types and their seat templates. Always scoped to the caller's company.</summary>
public interface IBusTypeService
{
    Task<IReadOnlyList<BusTypeSummaryDto>> ListAsync(CancellationToken cancellationToken);

    Task<BusTypeDto> GetAsync(Guid busTypeId, CancellationToken cancellationToken);

    Task<BusTypeDto> CreateAsync(SaveBusTypeRequest request, CancellationToken cancellationToken);

    /// <summary>Replaces name and seat layout. Existing trips keep their own seat snapshot.</summary>
    Task<BusTypeDto> UpdateAsync(Guid busTypeId, SaveBusTypeRequest request, CancellationToken cancellationToken);

    /// <summary>Deletes an unused bus type; one used by a bus is refused with 409.</summary>
    Task DeleteAsync(Guid busTypeId, CancellationToken cancellationToken);
}

public sealed class BusTypeService(IApplicationDbContext db, ICurrentUser currentUser) : IBusTypeService
{
    public async Task<IReadOnlyList<BusTypeSummaryDto>> ListAsync(CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        return await db.BusTypes
            .AsNoTracking()
            .Where(b => b.CompanyId == companyId)
            .OrderBy(b => b.Name)
            .Select(b => new BusTypeSummaryDto(
                b.Id,
                b.Name,
                b.Seats.Count(),
                db.Buses.Count(bus => bus.BusTypeId == b.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<BusTypeDto> GetAsync(Guid busTypeId, CancellationToken cancellationToken) =>
        ToDto(await FindOwnedAsync(busTypeId, cancellationToken));

    public async Task<BusTypeDto> CreateAsync(SaveBusTypeRequest request, CancellationToken cancellationToken)
    {
        var busType = BusType.Create(currentUser.RequireCompanyId(), request.Name, ToDefinitions(request.Seats));
        await EnsureNameAvailableAsync(busType, cancellationToken);

        db.BusTypes.Add(busType);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(busType);
    }

    public async Task<BusTypeDto> UpdateAsync(Guid busTypeId, SaveBusTypeRequest request, CancellationToken cancellationToken)
    {
        var busType = await FindOwnedAsync(busTypeId, cancellationToken);
        busType.Update(request.Name, ToDefinitions(request.Seats));
        await EnsureNameAvailableAsync(busType, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(busType);
    }

    public async Task DeleteAsync(Guid busTypeId, CancellationToken cancellationToken)
    {
        var busType = await FindOwnedAsync(busTypeId, cancellationToken);
        if (await db.Buses.AnyAsync(b => b.BusTypeId == busType.Id, cancellationToken))
        {
            throw AppException.Conflict(ErrorCodes.BusTypeInUse, "The bus type is used by at least one bus.");
        }

        db.BusTypes.Remove(busType);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Another company's bus type is reported exactly like a missing one (404).</summary>
    private async Task<BusType> FindOwnedAsync(Guid busTypeId, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        return await db.BusTypes
            .Include(b => b.Seats)
            .SingleOrDefaultAsync(b => b.Id == busTypeId && b.CompanyId == companyId, cancellationToken)
            ?? throw AppException.NotFound("Bus type not found.");
    }

    private async Task EnsureNameAvailableAsync(BusType busType, CancellationToken cancellationToken)
    {
        var taken = await db.BusTypes.AnyAsync(
            b => b.CompanyId == busType.CompanyId && b.NormalizedName == busType.NormalizedName && b.Id != busType.Id,
            cancellationToken);
        if (taken)
        {
            throw AppException.Conflict(ErrorCodes.BusTypeNameTaken, "The company already has a bus type with this name.");
        }
    }

    private static List<SeatDefinition> ToDefinitions(IReadOnlyList<SeatDto> seats) =>
        seats.Select(s => new SeatDefinition(s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber)).ToList();

    private static BusTypeDto ToDto(BusType busType) => new(
        busType.Id,
        busType.Name,
        busType.Seats
            .OrderBy(s => s.Row)
            .ThenBy(s => s.Column)
            .Select(s => new SeatDto(s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber))
            .ToList());
}
