using BusTicket.Application.Auth;

namespace BusTicket.Application.Abstractions;

/// <summary>
/// Adapter over ASP.NET Core Identity (user store, password hashing, lockout).
/// Keeps Identity types out of the application layer.
/// </summary>
public interface IIdentityService
{
    /// <summary>
    /// Creates an active Passenger account. Throws <c>AppException</c> with
    /// <c>email_already_registered</c> (409) or <c>validation_failed</c> (400).
    /// </summary>
    Task<AuthUser> RegisterPassengerAsync(string email, string password, string fullName, CancellationToken cancellationToken);

    /// <summary>
    /// Verifies credentials, counting failures towards lockout. Returns null for an unknown email,
    /// a wrong password, a locked-out or an inactive account, so callers cannot tell them apart.
    /// </summary>
    Task<AuthUser?> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Returns the user if it exists and is active; otherwise null.</summary>
    Task<AuthUser?> FindActiveUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the password of an active user. Throws <c>AppException</c> with
    /// <c>current_password_incorrect</c> or <c>validation_failed</c> (400).
    /// </summary>
    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);
}
