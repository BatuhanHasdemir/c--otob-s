using BusTicket.Application.Auth;
using BusTicket.Contracts.Companies;

namespace BusTicket.Application.Abstractions;

/// <summary>
/// Adapter over ASP.NET Core Identity (user store, password hashing, lockout).
/// Keeps Identity types out of the application layer.
/// A user "can sign in" when the account is active and, for a CompanyAdmin, the company is active too.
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
    /// a wrong password, a locked-out account or one that cannot sign in, so callers cannot tell them apart.
    /// </summary>
    Task<AuthUser?> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>Returns the user if it exists and can sign in; otherwise null.</summary>
    Task<AuthUser?> FindActiveUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the password of an active user. Throws <c>AppException</c> with
    /// <c>current_password_incorrect</c> or <c>validation_failed</c> (400).
    /// </summary>
    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>Creates an active CompanyAdmin of the company (same errors as registration).</summary>
    Task<CompanyAdminDto> CreateCompanyAdminAsync(
        Guid companyId, string email, string fullName, string password, CancellationToken cancellationToken);

    Task<IReadOnlyList<CompanyAdminDto>> ListCompanyAdminsAsync(Guid companyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetCompanyAdminIdsAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>Activates or deactivates an admin of the company. Returns false if no such admin exists.</summary>
    Task<bool> SetCompanyAdminActiveAsync(Guid companyId, Guid userId, bool isActive, CancellationToken cancellationToken);

    /// <summary>True when the user is an active admin of the company and the company is active.</summary>
    Task<bool> IsActiveCompanyAdminAsync(Guid userId, Guid companyId, CancellationToken cancellationToken);

    /// <summary>
    /// Email, role and company of existing users, for the audit viewer, which decides what it may show.
    /// Unknown ids are missing; a user without exactly one role has an empty role.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, AuthUser>> DescribeUsersAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
}
