using BusTicket.Application.Abstractions;
using BusTicket.Application.Audit;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Auth;
using BusTicket.Domain.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BusTicket.Contracts.Common;

namespace BusTicket.Application.Auth;

public sealed class AuthService(
    IApplicationDbContext db,
    IIdentityService identity,
    IAccessTokenIssuer accessTokens,
    IClock clock,
    ICurrentUser currentUser,
    ISecurityAuditLog securityAudit,
    IOptions<RefreshTokenOptions> refreshTokenOptions,
    ILogger<AuthService> logger) : IAuthService
{
    private TimeSpan RefreshTokenLifetime => refreshTokenOptions.Value.Lifetime;

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await identity.RegisterPassengerAsync(
            request.Email.Trim(), request.Password, request.FullName.Trim(), cancellationToken);

        return await StartSessionAsync(user, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await identity.CheckCredentialsAsync(request.Email.Trim(), request.Password, cancellationToken)
            ?? throw InvalidCredentials();

        return await StartSessionAsync(user, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var token = await FindAsync(request.RefreshToken, cancellationToken) ?? throw InvalidRefreshToken();

        if (token.IsRevoked)
        {
            // A revoked token presented again was stolen or replayed: end every session of this login.
            await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
            await securityAudit.RecordAsync(AuditNames.RefreshTokenReuseDetected, token.UserId);
            logger.LogWarning(
                "Refresh token reuse detected for user {UserId}; token family {FamilyId} revoked",
                token.UserId, token.FamilyId);
            throw InvalidRefreshToken();
        }

        if (token.IsExpired(now))
        {
            throw InvalidRefreshToken();
        }

        var user = await identity.FindActiveUserAsync(token.UserId, cancellationToken);
        if (user is null)
        {
            await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
            throw InvalidRefreshToken();
        }

        var (plainToken, tokenHash) = RefreshTokenCrypto.Generate();
        var next = token.Rotate(tokenHash, now, RefreshTokenLifetime, currentUser.IpAddress);
        db.RefreshTokens.Add(next);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // RevokedAtUtc is a concurrency token: another request rotated or revoked this token
            // at the same moment. Only one rotation may win.
            throw InvalidRefreshToken();
        }

        return CreateResponse(user, plainToken, next);
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken)
    {
        var token = await FindAsync(request.RefreshToken, cancellationToken);
        if (token is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, clock.UtcNow, cancellationToken);
        }
    }

    public async Task<AuthResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new AppException(ErrorKind.Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");

        await identity.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword, cancellationToken);
        await RevokeAllForUserAsync(userId, cancellationToken);

        var user = await identity.FindActiveUserAsync(userId, cancellationToken) ?? throw InvalidCredentials();
        return await StartSessionAsync(user, cancellationToken);
    }

    public Task RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        RevokeAllForUsersAsync([userId], cancellationToken);

    public async Task RevokeAllForUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return;
        }

        DateTime? now = clock.UtcNow;
        await db.RefreshTokens
            .Where(t => userIds.Contains(t.UserId) && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);
    }

    private async Task<AuthResponse> StartSessionAsync(AuthUser user, CancellationToken cancellationToken)
    {
        var (plainToken, tokenHash) = RefreshTokenCrypto.Generate();
        var token = RefreshToken.Issue(
            user.Id, tokenHash, Guid.CreateVersion7(), clock.UtcNow, RefreshTokenLifetime, currentUser.IpAddress);

        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);

        return CreateResponse(user, plainToken, token);
    }

    /// <summary>
    /// Revokes every active token of the family in a single UPDATE, so a rotation committed
    /// concurrently by another request is revoked as well (SQLite serializes the writes).
    /// </summary>
    private async Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        DateTime? now = nowUtc;
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAtUtc, now), cancellationToken);
    }

    private Task<RefreshToken?> FindAsync(string plainToken, CancellationToken cancellationToken)
    {
        var hash = RefreshTokenCrypto.Hash(plainToken);
        return db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    private AuthResponse CreateResponse(AuthUser user, string plainRefreshToken, RefreshToken refreshToken)
    {
        var accessToken = accessTokens.Issue(user);
        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            plainRefreshToken,
            refreshToken.ExpiresAtUtc,
            new UserInfo(user.Id, user.Email, user.FullName, user.Role, user.CompanyId));
    }

    private static AppException InvalidCredentials() =>
        new(ErrorKind.Unauthorized, ErrorCodes.InvalidCredentials, "Email or password is incorrect.");

    private static AppException InvalidRefreshToken() =>
        new(ErrorKind.Unauthorized, ErrorCodes.InvalidRefreshToken, "The refresh token is invalid or expired.");
}
