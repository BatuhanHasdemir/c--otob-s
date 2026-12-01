using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

public sealed class BusTypeConfiguration : IEntityTypeConfiguration<BusType>
{
    public void Configure(EntityTypeBuilder<BusType> builder)
    {
        builder.ToTable("BusTypes");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Name).IsRequired().HasMaxLength(BusType.NameMaxLength);
        builder.Property(b => b.NormalizedName).IsRequired().HasMaxLength(BusType.NameMaxLength);
        builder.HasIndex(b => new { b.CompanyId, b.NormalizedName }).IsUnique();

        builder.HasOne<Company>().WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);

        // The seat list is replaced as a whole; removed seats are deleted with the bus type's save.
        builder.HasMany(b => b.Seats)
            .WithOne()
            .HasForeignKey(s => s.BusTypeId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(b => b.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class BusTypeSeatConfiguration : IEntityTypeConfiguration<BusTypeSeat>
{
    public void Configure(EntityTypeBuilder<BusTypeSeat> builder)
    {
        builder.ToTable("BusTypeSeats");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        // PLAN.md §4: seat numbers and grid positions are unique within a template.
        builder.HasIndex(s => new { s.BusTypeId, s.SeatNumber }).IsUnique();
        builder.HasIndex(s => new { s.BusTypeId, s.Row, s.Column }).IsUnique();
    }
}

public sealed class BusConfiguration : IEntityTypeConfiguration<Bus>
{
    public void Configure(EntityTypeBuilder<Bus> builder)
    {
        builder.ToTable("Buses");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        // Normalized compact form ("34ABC123"); plates are unique across all companies.
        builder.Property(b => b.PlateNumber).IsRequired().HasMaxLength(PlateNumbers.MaxLength);
        builder.HasIndex(b => b.PlateNumber).IsUnique();
        builder.Property(b => b.IsActive).IsRequired();

        builder.HasOne<Company>().WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);

        // A bus type used by a bus cannot be deleted (the service reports 409 before the database would refuse).
        builder.HasOne<BusType>().WithMany().HasForeignKey(b => b.BusTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => b.CompanyId);
    }
}
