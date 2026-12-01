using Microsoft.AspNetCore.Identity;

namespace BusTicket.Infrastructure.Identity;

/// <summary>
/// Identity user. The domain never references this type; it refers to users by <c>Guid UserId</c>.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public const int FullNameMaxLength = 100;

    public string FullName { get; set; } = string.Empty;

    /// <summary>Set only for CompanyAdmin users.</summary>
    public Guid? CompanyId { get; set; }

    /// <summary>Inactive users cannot sign in or refresh tokens (deactivation arrives in phase 2).</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }
}
