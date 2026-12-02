using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Fleet;
using BusTicket.Domain.Fleet;
using Microsoft.EntityFrameworkCore;
using BusTicket.Contracts.Common;

namespace BusTicket.Application.Fleet;

/// <summary>Company admin use cases for buses. Always scoped to the caller's company.</summary>
public interface IBusService
{
    Task<IReadOnlyList<BusDto>> ListAsync(CancellationToken cancellationToken);

    Task<BusDto> GetAsync(Guid busId, CancellationToken cancellationToken);

    Task<BusDto> CreateAsync(CreateBusRequest request, CancellationToken cancellationToken);

    Task<BusDto> UpdateAsync(Guid busId, UpdateBusRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid busId, CancellationToken cancellationToken);
}

public sealed class BusService(IApplicationDbContext db, ICurrentUser currentUser) : IBusService
{
    public async Task<IReadOnlyList<BusDto>> ListAsync(CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var rows = await (
                from bus in db.Buses.AsNoTracking()
                join busType in db.BusTypes on bus.BusTypeId equals busType.Id
                where bus.CompanyId == companyId
                orderby bus.PlateNumber
                select new { Bus = bus, BusTypeName = busType.Name, SeatCount = busType.Seats.Count() })
            .ToListAsync(cancellationToken);

        return rows.Select(r => ToDto(r.Bus, r.BusTypeName, r.SeatCount)).ToList();
    }

    public async Task<BusDto> GetAsync(Guid busId, CancellationToken cancellationToken)
    {
        var bus = await FindOwnedBusAsync(busId, cancellationToken);
        return await ToDtoAsync(bus, cancellationToken);
    }

    public async Task<BusDto> CreateAsync(CreateBusRequest request, CancellationToken cancellationToken)
    {
        var busType = await FindOwnedBusTypeAsync(request.BusTypeId!.Value, cancellationToken);
        var bus = Bus.Create(currentUser.RequireCompanyId(), request.PlateNumber, busType);
        await EnsurePlateAvailableAsync(bus, cancellationToken);

        db.Buses.Add(bus);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(bus, busType.Name, busType.Seats.Count);
    }

    public async Task<BusDto> UpdateAsync(Guid busId, UpdateBusRequest request, CancellationToken cancellationToken)
    {
        var bus = await FindOwnedBusAsync(busId, cancellationToken);
        var busType = await FindOwnedBusTypeAsync(request.BusTypeId!.Value, cancellationToken);
        bus.Update(request.PlateNumber, busType, request.IsActive!.Value);
        await EnsurePlateAvailableAsync(bus, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return ToDto(bus, busType.Name, busType.Seats.Count);
    }

    public async Task DeleteAsync(Guid busId, CancellationToken cancellationToken)
    {
        var bus = await FindOwnedBusAsync(busId, cancellationToken);
        if (await db.Trips.AnyAsync(t => t.BusId == bus.Id, cancellationToken))
        {
            throw AppException.Conflict(ErrorCodes.BusHasTrips, "A bus with trips cannot be deleted; deactivate it instead.");
        }

        db.Buses.Remove(bus);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Bus> FindOwnedBusAsync(Guid busId, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        return await db.Buses.SingleOrDefaultAsync(b => b.Id == busId && b.CompanyId == companyId, cancellationToken)
            ?? throw AppException.NotFound("Bus not found.");
    }

    /// <summary>A bus type of another company is reported exactly like a missing one (404).</summary>
    private async Task<BusType> FindOwnedBusTypeAsync(Guid busTypeId, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        return await db.BusTypes
            .Include(b => b.Seats)
            .SingleOrDefaultAsync(b => b.Id == busTypeId && b.CompanyId == companyId, cancellationToken)
            ?? throw AppException.NotFound("Bus type not found.");
    }

    private async Task EnsurePlateAvailableAsync(Bus bus, CancellationToken cancellationToken)
    {
        // Plates are unique nationwide, so this check deliberately looks across all companies.
        var taken = await db.Buses
            .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .AnyAsync(b => b.PlateNumber == bus.PlateNumber && b.Id != bus.Id, cancellationToken);
        if (taken)
        {
            throw AppException.Conflict(ErrorCodes.PlateNumberTaken, "A bus with this plate number already exists.");
        }
    }

    private async Task<BusDto> ToDtoAsync(Bus bus, CancellationToken cancellationToken)
    {
        var busType = await db.BusTypes
            .AsNoTracking()
            .Where(b => b.Id == bus.BusTypeId)
            .Select(b => new { b.Name, SeatCount = b.Seats.Count() })
            .SingleAsync(cancellationToken);
        return ToDto(bus, busType.Name, busType.SeatCount);
    }

    private static BusDto ToDto(Bus bus, string busTypeName, int seatCount) => new(
        bus.Id, PlateNumbers.Format(bus.PlateNumber), bus.BusTypeId, busTypeName, seatCount, bus.IsActive);
}
