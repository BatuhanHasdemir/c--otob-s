using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Application.Common.Errors;
using BusTicket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Identity;

/// <summary>ASP.NET Core Identity adapter: user creation, credential checks with lockout, password change.</summary>
public sealed class IdentityService(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IClock clock) : IIdentityService
{
    private const int SqliteConstraintViolation = 19;

    public async Task<AuthUser> RegisterPassengerAsync(
        string email, string password, string fullName, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            FullName = fullName,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
        };

        try
        {
            // User and role link are written atomically; a concurrent duplicate either fails
            // Identity's uniqueness check or the unique index, both mapped to 409.
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                throw ToAppException(created);
            }

            var roleAdded = await userManager.AddToRoleAsync(user, Roles.Passenger);
            if (!roleAdded.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not assign the {Roles.Passenger} role: {DescribeCodes(roleAdded)}");
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw EmailAlreadyRegistered();
        }

        return ToAuthUser(user, Roles.Passenger);
    }

    public async Task<AuthUser?> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        // Counts failures and locks the account after the configured number of attempts.
        var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            return null;
        }

        return ToAuthUser(user, await GetSingleRoleAsync(user));
    }

    public async Task<AuthUser?> FindActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return null;
        }

        return ToAuthUser(user, await GetSingleRoleAsync(user));
    }

    public async Task ChangePasswordAsync(
        Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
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

    private async Task<string> GetSingleRoleAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return roles.Count == 1
            ? roles[0]
            : throw new InvalidOperationException($"User {user.Id} must have exactly one role but has {roles.Count}.");
    }

    private static AuthUser ToAuthUser(ApplicationUser user, string role) =>
        new(user.Id, user.Email ?? string.Empty, user.FullName, role, user.CompanyId);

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
