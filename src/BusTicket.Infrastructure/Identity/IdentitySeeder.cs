using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BusTicket.Infrastructure.Identity;

public sealed class PlatformAdminSeedOptions
{
    public const string SectionName = "Seed:PlatformAdmin";

    public string? Email { get; set; }

    /// <summary>Secret: provided through user-secrets or the Seed__PlatformAdmin__Password environment variable.</summary>
    public string? Password { get; set; }

    public string FullName { get; set; } = "Platform Yöneticisi";
}

/// <summary>
/// Runs at startup: makes sure the three roles exist and creates the first PlatformAdmin from
/// configuration if no account with that email exists yet. An existing account is never modified.
/// </summary>
public sealed class IdentitySeeder(
    AppDbContext db,
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<PlatformAdminSeedOptions> options,
    IClock clock,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(
                    await roleManager.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() }),
                    $"create role {role}");
            }
        }

        await SeedPlatformAdminAsync(cancellationToken);
    }

    private async Task SeedPlatformAdminAsync(CancellationToken cancellationToken)
    {
        var seed = options.Value;
        var hasEmail = !string.IsNullOrWhiteSpace(seed.Email);
        var hasPassword = !string.IsNullOrWhiteSpace(seed.Password);

        if (!hasEmail && !hasPassword)
        {
            logger.LogWarning("Seed:PlatformAdmin is not configured; no platform admin account was created");
            return;
        }

        if (!hasEmail || !hasPassword)
        {
            throw new InvalidOperationException(
                "Both Seed:PlatformAdmin:Email and Seed:PlatformAdmin:Password must be configured.");
        }

        var email = seed.Email!.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            FullName = seed.FullName,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        EnsureSucceeded(await userManager.CreateAsync(admin, seed.Password!), "create the platform admin");
        EnsureSucceeded(await userManager.AddToRoleAsync(admin, Roles.PlatformAdmin), "assign the platform admin role");
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Platform admin account created");
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            // Error codes only: descriptions could echo configuration values.
            throw new InvalidOperationException(
                $"Identity seeding failed to {operation}: {string.Join(", ", result.Errors.Select(e => e.Code))}");
        }
    }
}
