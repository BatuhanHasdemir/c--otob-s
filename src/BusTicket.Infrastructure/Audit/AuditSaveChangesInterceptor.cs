using BusTicket.Application.Abstractions;
using BusTicket.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BusTicket.Infrastructure.Audit;

/// <summary>
/// Writes audit records (PLAN.md §9) for the tracked changes of a <c>SaveChanges</c> into the same
/// <c>SaveChanges</c>, so a change and its record commit or roll back together and no service can forget to
/// write one. What is recorded is decided by <see cref="AuditPolicy"/>; the record's company by
/// <see cref="AuditCompanyResolver"/>. The actor comes from <see cref="ICurrentUser"/> (null outside a request,
/// i.e. a background job). Bulk <c>ExecuteUpdate</c>/<c>ExecuteDelete</c> bypass the change tracker and are used
/// only for refresh tokens, which are not audited.
/// </summary>
public sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser, IClock clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
        {
            // In synchronous mode every query inside runs synchronously, so the task is already complete.
            AppendAsync(context, synchronous: true, CancellationToken.None).GetAwaiter().GetResult();
        }

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            await AppendAsync(context, synchronous: false, cancellationToken);
        }

        return result;
    }

    private async Task AppendAsync(DbContext context, bool synchronous, CancellationToken cancellationToken)
    {
        // SaveChanges runs DetectChanges only after the interceptors, so do it here to see every change.
        context.ChangeTracker.DetectChanges();
        var entries = context.ChangeTracker.Entries().ToList();
        EnsureAppendOnly(entries);

        var drafts = AuditPolicy.Collect(entries);
        if (drafts.Count == 0)
        {
            return;
        }

        var lookups = await AuditCompanyResolver.ResolveAsync(context, entries, drafts, synchronous, cancellationToken);
        var now = clock.UtcNow;
        foreach (var draft in drafts)
        {
            context.Add(AuditLog.Record(
                now,
                currentUser.UserId,
                lookups.CompanyOf(draft.Link),
                draft.Action,
                draft.EntityName,
                draft.EntityId.ToString(),
                draft.ToJson(lookups.RoleName),
                currentUser.IpAddress));
        }
    }

    private static void EnsureAppendOnly(IEnumerable<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry> entries)
    {
        if (entries.Any(e => e.Entity is AuditLog && e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Audit records are append-only; they cannot be changed or deleted.");
        }
    }
}
