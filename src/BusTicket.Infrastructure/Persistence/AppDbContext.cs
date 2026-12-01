using BusTicket.Application.Abstractions;
using BusTicket.Infrastructure.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context (SQLite). Entity configuration lives in
/// <c>Persistence/Configurations</c> as <see cref="IEntityTypeConfiguration{TEntity}"/> classes;
/// the domain model carries no EF attributes.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        PersistenceConventions.Apply(configurationBuilder);
    }
}
