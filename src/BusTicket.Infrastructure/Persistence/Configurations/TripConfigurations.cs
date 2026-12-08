using BusTicket.Domain.Bookings;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Locations;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

public sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("Cities");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(City.NameMaxLength);
        builder.HasIndex(c => c.Name).IsUnique();
        builder.HasIndex(c => c.PlateCode).IsUnique();

        // Reference data lives in the migration, so every database (dev, test) has the same 81 rows.
        builder.HasData(TurkishProvinces.All.Select(c => new { c.Id, c.Name, c.PlateCode }));
    }
}

public sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable("Trips", table =>
        {
            // Database-level guards for the invariants the domain already enforces.
            table.HasCheckConstraint("CK_Trips_DifferentCities", "\"OriginCityId\" <> \"DestinationCityId\"");
            table.HasCheckConstraint("CK_Trips_ArrivalAfterDeparture", "\"ArrivalUtc\" > \"DepartureUtc\"");
            table.HasCheckConstraint("CK_Trips_ListPriceAbovePrice", "\"ListPrice\" IS NULL OR \"ListPrice\" > \"Price\"");
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.HasOne<Company>().WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Bus>().WithMany().HasForeignKey(t => t.BusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<City>().WithMany().HasForeignKey(t => t.OriginCityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<City>().WithMany().HasForeignKey(t => t.DestinationCityId).OnDelete(DeleteBehavior.Restrict);

        // Search: route + departure; conflict check: bus + departure; company list: company + departure.
        builder.HasIndex(t => new { t.OriginCityId, t.DestinationCityId, t.DepartureUtc });
        builder.HasIndex(t => new { t.BusId, t.DepartureUtc });
        builder.HasIndex(t => new { t.CompanyId, t.DepartureUtc });

        builder.HasMany(t => t.Seats).WithOne().HasForeignKey(s => s.TripId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(t => t.HasTakenSeats);
        builder.Ignore(t => t.IsDiscounted);
    }
}

public sealed class TripSeatConfiguration : IEntityTypeConfiguration<TripSeat>
{
    public void Configure(EntityTypeBuilder<TripSeat> builder)
    {
        builder.ToTable("TripSeats");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasIndex(s => new { s.TripId, s.SeatNumber }).IsUnique();

        // SQLite has no rowversion: Version is incremented by every state change and by Touch(),
        // and checked by EF in the UPDATE's WHERE clause (PLAN.md §6.1-a/b).
        builder.Property(s => s.Version).IsConcurrencyToken();
        builder.Ignore(s => s.IsTaken);

        // The booking holding a pending or sold seat.
        builder.HasOne<Booking>().WithMany().HasForeignKey(s => s.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}
