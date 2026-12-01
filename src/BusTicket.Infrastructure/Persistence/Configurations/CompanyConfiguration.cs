using BusTicket.Domain.Companies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

public sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("Companies");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Name).IsRequired().HasMaxLength(Company.NameMaxLength);
        builder.Property(c => c.NormalizedName).IsRequired().HasMaxLength(Company.NameMaxLength);
        builder.HasIndex(c => c.NormalizedName).IsUnique();
        builder.Property(c => c.IsActive).IsRequired();
    }
}
