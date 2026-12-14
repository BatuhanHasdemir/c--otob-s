using BusTicket.Domain.Audit;
using BusTicket.Domain.Auth;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Locations;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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

    DbSet<ConnectingPurchase> ConnectingPurchases { get; }

    DbSet<ConnectingPurchaseLeg> ConnectingPurchaseLegs { get; }

    DbSet<ConnectingPassenger> ConnectingPassengers { get; }

    DbSet<SimulatedPurchaseOperation> SimulatedPurchaseOperations { get; }

    DbSet<Booking> Bookings { get; }

    DbSet<Ticket> Tickets { get; }

    DbSet<Payment> Payments { get; }

    DbSet<Refund> Refunds { get; }

    /// <summary>Append-only: rows are added by the audit interceptor and security events, never changed.</summary>
    DbSet<AuditLog> AuditLogs { get; }

    /// <summary>
    /// Used for explicit transactions. On SQLite <c>BeginTransactionAsync</c> issues <c>BEGIN IMMEDIATE</c>,
    /// i.e. it takes the single write lock up front, so a check-then-insert inside it cannot race.
    /// </summary>
    DatabaseFacade Database { get; }

    /// <summary>Runs related reads against one committed snapshot without reserving the writer lock.</summary>
    Task<T> ReadSnapshotAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken);

    /// <summary>Cleared before a step that must re-read rows another request may have changed meanwhile.</summary>
    ChangeTracker ChangeTracker { get; }

    bool IsWriteLockTimeout(Exception exception);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
