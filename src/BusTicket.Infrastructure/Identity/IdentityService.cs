using BusTicket.Application.Abstractions;
using BusTicket.Application.Audit;
using BusTicket.Application.Auth;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Companies;
using BusTicket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BusTicket.Contracts.Common;

namespace BusTicket.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity adapter: user creation, credential checks with lockout, password change and
/// company admin management. A user can sign in only while active and, for a CompanyAdmin, while the
/// company is active.
/// </summary>
public sealed class IdentityService(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ISecurityAuditLog securityAudit,
    IClock clock) : IIdentityService
{
    private const int SqliteConstraintViolation = 19;

    public async Task<AuthUser> RegisterPassengerAsync(
        string email, string password, string fullName, CancellationToken cancellationToken)
    {
        var user = NewUser(email, fullName, companyId: null);
        await CreateWithRoleAsync(user, password, Roles.Passenger, cancellationToken);
        return ToAuthUser(user, Roles.Passenger);
    }

    public async Task<AuthUser?> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || !await CanSignInAsync(user, cancellationToken))
        {
            return null;
        }

        // Counts failures and locks the account after the configured number of attempts. Only the attempt that
        // locks the account is a security event; attempts while it is already locked are not recorded again.
        var wasLockedOut = await userManager.IsLockedOutAsync(user);
        var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            if (result.IsLockedOut && !wasLockedOut)
            {
                await securityAudit.RecordAsync(AuditNames.AccountLockedOut, user.Id);
            }

            return null;
        }

        return ToAuthUser(user, await GetSingleRoleAsync(user));
    }

    public async Task<AuthUser?> FindActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !await CanSignInAsync(user, cancellationToken))
        {
            return null;
        }

        return ToAuthUser(user, await GetSingleRoleAsync(user));
    }

    public async Task ChangePasswordAsync(
        Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !await CanSignInAsync(user, cancellationToken))
        {
            throw new AppException(ErrorKind.Unauthorized, ErrorCodes.Unauthorized, "Authentication is required.");
        }

        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            throw new AppException(
                ErrorKind.Validation, ErrorCodes.CurrentPasswordIncorrect, "The current password is incorrect.");
        }

        throw ToAppException(result);
    }

    public async Task<CompanyAdminDto> CreateCompanyAdminAsync(
        Guid companyId, string email, string fullName, string password, CancellationToken cancellationToken)
    {
        var user = NewUser(email, fullName, companyId);
        await CreateWithRoleAsync(user, password, Roles.CompanyAdmin, cancellationToken);
        return ToCompanyAdminDto(user);
    }

    public async Task<IReadOnlyList<CompanyAdminDto>> ListCompanyAdminsAsync(Guid companyId, CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .Where(u => u.CompanyId == companyId)
            .OrderBy(u => u.Email)
            .Select(u => new CompanyAdminDto(u.Id, u.Email ?? string.Empty, u.FullName, u.IsActive, u.CreatedAtUtc))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetCompanyAdminIdsAsync(Guid companyId, CancellationToken cancellationToken) =>
        await db.Users
            .Where(u => u.CompanyId == companyId)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> SetCompanyAdminActiveAsync(
        Guid companyId, Guid userId, bool isActive, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.CompanyId == companyId, cancellationToken);
        if (user is null)
        {
            return false;
        }

        user.IsActive = isActive;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Could not update user {userId}: {DescribeCodes(result)}");
        }

        return true;
    }

    public Task<bool> IsActiveCompanyAdminAsync(Guid userId, Guid companyId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(
            u => u.Id == userId
                && u.IsActive
                && u.CompanyId == companyId
                && db.Companies.Any(c => c.Id == companyId && c.IsActive),
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, AuthUser>> DescribeUsersAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, AuthUser>();
        }

        var users = await db.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Email, u.FullName, u.CompanyId })
            .ToListAsync(cancellationToken);
        var roles = await (
                from link in db.UserRoles
                join role in db.Roles on link.RoleId equals role.Id
                where userIds.Contains(link.UserId)
                select new { link.UserId, role.Name })
            .ToListAsync(cancellationToken);

        return users.ToDictionary(
            u => u.Id,
            u =>
            {
                var userRoles = roles.Where(r => r.UserId == u.Id).Select(r => r.Name ?? string.Empty).ToList();
                return new AuthUser(
                    u.Id, u.Email ?? string.Empty, u.FullName, userRoles.Count == 1 ? userRoles[0] : string.Empty, u.CompanyId);
            });
    }

    private ApplicationUser NewUser(string email, string fullName, Guid? companyId) => new()
    {
        Id = Guid.CreateVersion7(),
        UserName = email,
        Email = email,
        FullName = fullName,
        CompanyId = companyId,
        IsActive = true,
        CreatedAtUtc = clock.UtcNow,
    };

    /// <summary>
    /// User and role link are written atomically; a concurrent duplicate either fails Identity's
    /// uniqueness check or the unique index, both mapped to 409.
    /// </summary>
    private async Task CreateWithRoleAsync(
        ApplicationUser user, string password, string role, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                throw ToAppException(created);
            }

            var roleAdded = await userManager.AddToRoleAsync(user, role);
            if (!roleAdded.Succeeded)
            {
                throw new InvalidOperationException($"Could not assign the {role} role: {DescribeCodes(roleAdded)}");
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw EmailAlreadyRegistered();
        }
    }

    private async Task<bool> CanSignInAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        if (!user.IsActive)
        {
            return false;
        }

        return user.CompanyId is not { } companyId
            || await db.Companies.AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken);
    }

    private async Task<string> GetSingleRoleAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return roles.Count == 1
            ? roles[0]
            : throw new InvalidOperationException($"User {user.Id} must have exactly one role but has {roles.Count}.");
    }

    private static AuthUser ToAuthUser(ApplicationUser user, string role) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, role, user.CompanyId);

    private static CompanyAdminDto ToCompanyAdminDto(ApplicationUser user) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, user.IsActive, user.CreatedAtUtc);

    private static AppException ToAppException(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return EmailAlreadyRegistered();
        }

        // Same shape as ASP.NET Core's ValidationProblemDetails: field name -> messages.
        var errors = result.Errors
            .GroupBy(e => FieldFor(e.Code))
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        return AppException.Validation(
            "One or more validation errors occurred.",
            new Dictionary<string, object?> { ["errors"] = errors });
    }

    private static string FieldFor(string identityErrorCode) => identityErrorCode switch
    {
        _ when identityErrorCode.StartsWith("Password", StringComparison.Ordinal) => "Password",
        nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName) => "Email",
        _ => "General",
    };

    private static AppException EmailAlreadyRegistered() =>
        AppException.Conflict(ErrorCodes.EmailAlreadyRegistered, "An account with this email already exists.");

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintViolation };

    private static string DescribeCodes(IdentityResult result) =>
        string.Join(", ", result.Errors.Select(e => e.Code));
}
