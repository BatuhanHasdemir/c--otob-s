using System.Linq.Expressions;
using BusTicket.Application.Abstractions;
using BusTicket.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Persistence;

/// <summary>A context that knows which company the current caller belongs to (CompanyAdmin only).</summary>
public interface ICompanyScopedDbContext
{
    Guid? CurrentCompanyId { get; }
}

/// <summary>
/// Safety net for multi-company data (PLAN.md §3). Every <see cref="ICompanyOwned"/> entity gets the
/// named query filter <c>CompanyId == CurrentCompanyId</c>. The filter fails closed: a caller without a
/// company (passenger, anonymous, platform admin, background job) sees no company-owned rows unless the
/// query opts out on purpose with <c>IgnoreQueryFilters([CompanyIsolation.FilterName])</c>.
/// Services still check ownership explicitly; this only catches a forgotten check.
/// </summary>
public static class CompanyIsolation
{
    public const string FilterName = QueryFilters.CompanyIsolation;

    public static void ApplyQueryFilters<TContext>(ModelBuilder modelBuilder, TContext context)
        where TContext : DbContext, ICompanyScopedDbContext
    {
        // A member access on the context instance is re-evaluated for every query, so each
        // DbContext (i.e. each request) filters by its own caller even though the model is cached.
        var currentCompanyId = Expression.Property(
            Expression.Constant(context, typeof(TContext)),
            nameof(ICompanyScopedDbContext.CurrentCompanyId));

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (entityType.BaseType is not null || !typeof(ICompanyOwned).IsAssignableFrom(clrType))
            {
                continue;
            }

            var entity = Expression.Parameter(clrType, "entity");
            var entityCompanyId = Expression.Convert(
                Expression.Property(entity, nameof(ICompanyOwned.CompanyId)), typeof(Guid?));
            var filter = Expression.Lambda(Expression.Equal(entityCompanyId, currentCompanyId), entity);

            modelBuilder.Entity(clrType).HasQueryFilter(FilterName, filter);
        }
    }
}
