using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Pnr).HasMaxLength(BookingReference.Length).IsFixedLength();
        builder.HasIndex(b => b.Pnr).IsUnique(); // NULL until confirmed; SQLite allows many NULLs in a unique index.

        // PLAN.md §6.2: one booking per (user, Idempotency-Key).
        builder.Property(b => b.IdempotencyKey).IsRequired().HasMaxLength(Booking.IdempotencyKeyMaxLength);
        builder.HasIndex(b => new { b.UserId, b.IdempotencyKey }).IsUnique();
        builder.Property(b => b.RequestHash).IsRequired().HasMaxLength(64);
        builder.Property(b => b.FailureCode).HasMaxLength(Payment.FailureCodeMaxLength);

        // The sweeper looks for old pending bookings.
        builder.HasIndex(b => new { b.Status, b.CreatedAtUtc });

        // Confirmation and expiry must not both change the same booking.
        builder.Property(b => b.Version).IsConcurrencyToken();

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Trip>().WithMany().HasForeignKey(b => b.TripId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Tickets).WithOne().HasForeignKey(t => t.BookingId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(b => b.Tickets).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.PassengerName).IsRequired().HasMaxLength(Booking.PassengerNameMaxLength);

        builder.HasOne<TripSeat>().WithMany().HasForeignKey(t => t.TripSeatId).OnDelete(DeleteBehavior.Restrict);

        // Second safety net against double sale (decided in phase 4): at most one active ticket per seat,
        // enforced by the database itself. Cancelled tickets (phase 6) fall outside the filter.
        builder.HasIndex(t => t.TripSeatId)
            .IsUnique()
            .HasFilter("\"Status\" = 'Active'")
            .HasDatabaseName("UX_Tickets_TripSeatId_Active");
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.GatewayReference).HasMaxLength(Payment.GatewayReferenceMaxLength);
        builder.Property(p => p.FailureCode).HasMaxLength(Payment.FailureCodeMaxLength);
        builder.HasOne<Booking>().WithMany().HasForeignKey(p => p.BookingId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasOne<Payment>().WithMany().HasForeignKey(r => r.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ticket>().WithMany().HasForeignKey(r => r.TicketId).OnDelete(DeleteBehavior.Restrict);

        // PLAN.md §4: at most one refund per ticket; compensation refunds have no ticket.
        builder.HasIndex(r => r.TicketId).IsUnique().HasFilter("\"TicketId\" IS NOT NULL");
    }
}
