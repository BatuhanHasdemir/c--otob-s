using BusTicket.Application.Abstractions;
using BusTicket.Domain.Audit;
using BusTicket.Domain.Auth;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Locations;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Identity;
using BusTicket.Infrastructure.Persistence.Conventions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context (SQLite), including the ASP.NET Core Identity tables.
/// Entity configuration lives in <c>Persistence/Configurations</c> as
/// <see cref="IEntityTypeConfiguration{TEntity}"/> classes; the domain model carries no EF attributes.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options),
        IApplicationDbContext,
        ICompanyScopedDbContext
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<BusType> BusTypes => Set<BusType>();

    public DbSet<Bus> Buses => Set<Bus>();

    public DbSet<City> Cities => Set<City>();

    public DbSet<Trip> Trips => Set<Trip>();

    public DbSet<TripSeat> TripSeats => Set<TripSeat>();

    public DbSet<ConnectingPurchase> ConnectingPurchases => Set<ConnectingPurchase>();

    public DbSet<ConnectingPurchaseLeg> ConnectingPurchaseLegs => Set<ConnectingPurchaseLeg>();

    public DbSet<ConnectingPassenger> ConnectingPassengers => Set<ConnectingPassenger>();

    public DbSet<SimulatedPurchaseOperation> SimulatedPurchaseOperations => Set<SimulatedPurchaseOperation>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<Refund> Refunds => Set<Refund>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <summary>The caller's company, used by the company isolation query filter. Only CompanyAdmins have one.</summary>
    public Guid? CurrentCompanyId =>
        currentUser.Role == Application.Auth.Roles.CompanyAdmin ? currentUser.CompanyId : null;

    public bool IsWriteLockTimeout(Exception exception) =>
        exception.GetBaseException() is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 5 or 6 };

    public async Task<T> ReadSnapshotAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        await Database.OpenConnectionAsync(cancellationToken);
        try
        {
            // The first SELECT pins the WAL snapshot. EF borrows the transaction for all subsequent queries.
            var connection = (SqliteConnection)Database.GetDbConnection();
            await using var transaction = connection.BeginTransaction(deferred: true);
            await using var enlistment = await Database.UseTransactionAsync(transaction, cancellationToken);
            return await read();
        }
        finally
        {
            await Database.CloseConnectionAsync();
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        CompanyIsolation.ApplyQueryFilters(builder, this);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        PersistenceConventions.Apply(configurationBuilder);
    }
}
