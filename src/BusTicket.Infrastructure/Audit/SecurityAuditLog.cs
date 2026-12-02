using BusTicket.Application.Abstractions;
using BusTicket.Application.Audit;
using BusTicket.Contracts.Audit;
using BusTicket.Domain.Audit;
using BusTicket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Audit;

public sealed class SecurityAuditLog(AppDbContext db, ICurrentUser currentUser, IClock clock) : ISecurityAuditLog
{
    public async Task RecordAsync(string action, Guid userId)
    {
        var companyId = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.CompanyId)
            .SingleOrDefaultAsync(CancellationToken.None);

        db.AuditLogs.Add(AuditLog.Record(
            clock.UtcNow,
            currentUser.UserId,
            companyId,
            action,
            AuditNames.User,
            userId.ToString(),
            "{}",
            currentUser.IpAddress));
        await db.SaveChangesAsync(CancellationToken.None);
    }
}
