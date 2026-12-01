using BusTicket.Application.Contracts.Auth;

namespace BusTicket.Application.Auth;

public interface IAuthService
{
    /// <summary>Creates a Passenger account and signs it in.</summary>
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    /// <summary>Rotates the refresh token. A reused (already revoked) token revokes its whole family.</summary>
    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken);

    /// <summary>Revokes the token family of the given refresh token. Unknown tokens are ignored.</summary>
    Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the caller's password, revokes all of their refresh tokens and starts a new session.</summary>
    Task<AuthResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Revokes every active refresh token of the user (password change, deactivation).</summary>
    Task RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Revokes every active refresh token of the given users (company deactivation).</summary>
    Task RevokeAllForUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
