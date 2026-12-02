using BusTicket.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BusTicket.Infrastructure.Persistence.Configurations;

/// <summary>
/// Append-only table (PLAN.md §9). Besides the interceptor's check, the migration adds SQLite triggers that
/// abort any UPDATE or DELETE, so not even raw SQL through the application can rewrite history.
/// </summary>
public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();

        builder.Property(a => a.OccurredAtUtc).IsRequired();
        builder.Property(a => a.Action).IsRequired().HasMaxLength(AuditLog.ActionMaxLength);
        builder.Property(a => a.EntityName).IsRequired().HasMaxLength(AuditLog.EntityNameMaxLength);
        builder.Property(a => a.EntityId).IsRequired().HasMaxLength(AuditLog.EntityIdMaxLength);
        builder.Property(a => a.ChangesJson).IsRequired();
        builder.Property(a => a.IpAddress).HasMaxLength(AuditLog.IpAddressMaxLength);

        // Company admins read their company's records newest first; the platform admin filters by time and entity.
        builder.HasIndex(a => new { a.CompanyId, a.OccurredAtUtc });
        builder.HasIndex(a => a.OccurredAtUtc);
        builder.HasIndex(a => new { a.EntityName, a.EntityId });
    }
}
