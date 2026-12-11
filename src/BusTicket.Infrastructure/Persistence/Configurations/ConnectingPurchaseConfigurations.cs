using BusTicket.Domain.Bookings;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Locations;
using BusTicket.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

public sealed class ConnectingPurchaseConfiguration : IEntityTypeConfiguration<ConnectingPurchase>
{
    public void Configure(EntityTypeBuilder<ConnectingPurchase> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Version).IsConcurrencyToken();
        b.Property(x => x.Key).HasMaxLength(Booking.IdempotencyKeyMaxLength);
        b.Property(x => x.RequestHash).HasMaxLength(64);
        b.HasIndex(x => new { x.UserId, x.Key }).IsUnique();
        b.HasIndex(x => new { x.State, x.ExpiresUtc });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ConnectingPurchaseLegConfiguration : IEntityTypeConfiguration<ConnectingPurchaseLeg>
{
    public void Configure(EntityTypeBuilder<ConnectingPurchaseLeg> b)
    {
        b.ToTable(t => t.HasCheckConstraint("CK_ConnectingPurchaseLeg_Position", "Position IN (1, 2)"));
        b.HasKey(x => new { x.PurchaseId, x.Position });
        b.HasIndex(x => x.BookingId).IsUnique();
        b.HasIndex(x => x.AllocationPaymentId).IsUnique();
        b.HasOne<ConnectingPurchase>().WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.AllocationPaymentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<City>().WithMany().HasForeignKey(x => x.OriginCityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<City>().WithMany().HasForeignKey(x => x.DestinationCityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ConnectingPassengerConfiguration : IEntityTypeConfiguration<ConnectingPassenger>
{
    public void Configure(EntityTypeBuilder<ConnectingPassenger> b)
    {
        b.HasKey(x => new { x.PurchaseId, x.Position });
        b.Property(x => x.FullName).HasMaxLength(Booking.PassengerNameMaxLength);
        b.HasIndex(x => new { x.PurchaseId, x.FirstSeat }).IsUnique();
        b.HasIndex(x => new { x.PurchaseId, x.SecondSeat }).IsUnique();
        b.HasOne<ConnectingPurchase>().WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SimulatedPurchaseOperationConfiguration : IEntityTypeConfiguration<SimulatedPurchaseOperation>
{
    public void Configure(EntityTypeBuilder<SimulatedPurchaseOperation> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.Kind, x.BusinessKey }).IsUnique();
        b.HasIndex(x => x.Reference).IsUnique().HasFilter("Succeeded = 1");
        b.HasOne<ConnectingPurchase>().WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SimulatedPurchaseOperation>().WithMany().HasForeignKey(x => x.ChargeId).OnDelete(DeleteBehavior.Restrict);
    }
}
