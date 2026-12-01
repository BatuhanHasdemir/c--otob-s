using BusTicket.Domain.Auth;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Locations;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace BusTicket.Application.Abstractions;

/// <summary>
/// The persistence boundary used by application services. Implemented by the EF Core
/// <c>AppDbContext</c> in Infrastructure. Entity sets are added here as features introduce them;
/// there is deliberately no generic repository on top of it (DbContext already is one).
/// Company-owned sets (<see cref="BusTypes"/>, <see cref="Buses"/>, <see cref="Trips"/>) are filtered to the
/// caller's company by a query filter; services still check ownership explicitly.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Company> Companies { get; }

    DbSet<BusType> BusTypes { get; }

    DbSet<Bus> Buses { get; }

    DbSet<City> Cities { get; }

    DbSet<Trip> Trips { get; }

    DbSet<TripSeat> TripSeats { get; }

    /// <summary>
    /// Used for explicit transactions. On SQLite <c>BeginTransactionAsync</c> issues <c>BEGIN IMMEDIATE</c>,
    /// i.e. it takes the single write lock up front, so a check-then-insert inside it cannot race.
    /// </summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
