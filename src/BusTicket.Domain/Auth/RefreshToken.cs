using BusTicket.Domain.Common;

namespace BusTicket.Domain.Auth;

/// <summary>
/// A refresh token record. Only the SHA-256 hash of the token is stored, so a leaked database
/// cannot be used to sign in. Tokens issued from the same login share a <see cref="FamilyId"/>;
/// every refresh rotates the token (the old one is revoked and points to its replacement).
/// </summary>
public sealed class RefreshToken
{
    public const int MaxIpAddressLength = 45;

    private RefreshToken()
    {
        // Used by EF Core.
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public Guid FamilyId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public string? CreatedByIp { get; private set; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public static RefreshToken Issue(
        Guid userId,
        string tokenHash,
        Guid familyId,
        DateTime nowUtc,
        TimeSpan lifetime,
        string? createdByIp)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User id is required.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        EnsureUtc(nowUtc);
        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), "Lifetime must be positive.");
        }

        return new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = tokenHash,
            FamilyId = familyId,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = nowUtc + lifetime,
            CreatedByIp = Truncate(createdByIp),
        };
    }

    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;

    public bool IsActive(DateTime nowUtc) => !IsRevoked && !IsExpired(nowUtc);

    /// <summary>
    /// Replaces this token with a new one in the same family and revokes this one.
    /// Only an active token can be rotated.
    /// </summary>
    public RefreshToken Rotate(string newTokenHash, DateTime nowUtc, TimeSpan lifetime, string? createdByIp)
    {
        EnsureUtc(nowUtc);
        if (!IsActive(nowUtc))
        {
            throw new DomainException("refresh_token_inactive", "Only an active refresh token can be rotated.");
        }

        var next = Issue(UserId, newTokenHash, FamilyId, nowUtc, lifetime, createdByIp);
        RevokedAtUtc = nowUtc;
        ReplacedByTokenId = next.Id;
        return next;
    }

    /// <summary>Revokes the token. Revoking an already revoked token keeps the original time.</summary>
    public void Revoke(DateTime nowUtc)
    {
        EnsureUtc(nowUtc);
        RevokedAtUtc ??= nowUtc;
    }

    private static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Time must be UTC.", nameof(value));
        }
    }

    private static string? Truncate(string? ipAddress) =>
        ipAddress is { Length: > MaxIpAddressLength } ? ipAddress[..MaxIpAddressLength] : ipAddress;
}
