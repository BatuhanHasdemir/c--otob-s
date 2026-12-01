using BusTicket.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.FullName).IsRequired().HasMaxLength(ApplicationUser.FullNameMaxLength);
        builder.Property(u => u.IsActive).IsRequired();
        builder.Property(u => u.CreatedAtUtc).IsRequired();

        // Identity's default email index is not unique; make the database enforce it too.
        builder.HasIndex(u => u.NormalizedEmail).IsUnique();

        // The foreign key to Company is added together with the Company entity in phase 2.
        builder.HasIndex(u => u.CompanyId);
    }
}
