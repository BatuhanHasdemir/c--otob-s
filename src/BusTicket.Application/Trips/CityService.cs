using System.Globalization;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Contracts.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

public interface ICityService
{
    Task<IReadOnlyList<CityDto>> ListAsync(CancellationToken cancellationToken);
}

public sealed class CityService(IApplicationDbContext db) : ICityService
{
    // SQLite sorts by code point (Ç, İ, Ş ... after Z); 81 rows are sorted in memory with Turkish rules.
    private static readonly StringComparer TurkishOrder =
        StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: false);

    public async Task<IReadOnlyList<CityDto>> ListAsync(CancellationToken cancellationToken)
    {
        var cities = await db.Cities
            .AsNoTracking()
            .Select(c => new CityDto(c.Id, c.Name, c.PlateCode))
            .ToListAsync(cancellationToken);

        return cities.OrderBy(c => c.Name, TurkishOrder).ToList();
    }
}
