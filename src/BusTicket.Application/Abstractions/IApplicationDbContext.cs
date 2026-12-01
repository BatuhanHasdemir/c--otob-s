using BusTicket.Domain.Auth;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Abstractions;

/// <summary>
/// The persistence boundary used by application services. Implemented by the EF Core
/// <c>AppDbContext</c> in Infrastructure. Entity sets are added here as features introduce them;
/// there is deliberately no generic repository on top of it (DbContext already is one).
/// </summary>
public interface IApplicationDbContext
{
    DbSet<RefreshToken> RefreshTokens { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
