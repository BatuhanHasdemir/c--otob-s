using BusTicket.Domain.Auth;
using BusTicket.Domain.Common;

namespace BusTicket.UnitTests.Auth;

public sealed class RefreshTokenTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Issue_creates_an_active_token()
    {
        var familyId = Guid.NewGuid();

        var token = RefreshToken.Issue(UserId, "HASH", familyId, Now, Lifetime, "127.0.0.1");

        Assert.NotEqual(Guid.Empty, token.Id);
        Assert.Equal(UserId, token.UserId);
        Assert.Equal(familyId, token.FamilyId);
        Assert.Equal(Now + Lifetime, token.ExpiresAtUtc);
        Assert.True(token.IsActive(Now));
        Assert.False(token.IsRevoked);
    }

    [Fact]
    public void Token_expires_at_the_end_of_its_lifetime()
    {
        var token = RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), Now, Lifetime, null);

        Assert.True(token.IsActive(Now + Lifetime - TimeSpan.FromTicks(1)));
        Assert.False(token.IsActive(Now + Lifetime));
        Assert.True(token.IsExpired(Now + Lifetime));
    }

    [Fact]
    public void Rotate_issues_a_successor_in_the_same_family_and_revokes_the_old_token()
    {
        var token = RefreshToken.Issue(UserId, "OLD", Guid.NewGuid(), Now, Lifetime, null);
        var later = Now.AddMinutes(20);

        var next = token.Rotate("NEW", later, Lifetime, null);

        Assert.Equal(token.FamilyId, next.FamilyId);
        Assert.Equal(token.UserId, next.UserId);
        Assert.Equal("NEW", next.TokenHash);
        Assert.Equal(later + Lifetime, next.ExpiresAtUtc);
        Assert.Equal(later, token.RevokedAtUtc);
        Assert.Equal(next.Id, token.ReplacedByTokenId);
        Assert.True(next.IsActive(later));
    }

    [Fact]
    public void Revoked_token_cannot_be_rotated()
    {
        var token = RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), Now, Lifetime, null);
        token.Revoke(Now);

        var exception = Assert.Throws<DomainException>(() => token.Rotate("NEW", Now, Lifetime, null));
        Assert.Equal("refresh_token_inactive", exception.Code);
    }

    [Fact]
    public void Expired_token_cannot_be_rotated()
    {
        var token = RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), Now, Lifetime, null);

        Assert.Throws<DomainException>(() => token.Rotate("NEW", Now + Lifetime, Lifetime, null));
    }

    [Fact]
    public void Revoke_is_idempotent_and_keeps_the_first_time()
    {
        var token = RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), Now, Lifetime, null);

        token.Revoke(Now.AddMinutes(1));
        token.Revoke(Now.AddMinutes(5));

        Assert.Equal(Now.AddMinutes(1), token.RevokedAtUtc);
    }

    [Fact]
    public void Non_utc_time_is_rejected()
    {
        var local = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Local);

        Assert.Throws<ArgumentException>(() => RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), local, Lifetime, null));
    }

    [Fact]
    public void Invalid_arguments_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => RefreshToken.Issue(Guid.Empty, "HASH", Guid.NewGuid(), Now, Lifetime, null));
        Assert.Throws<ArgumentException>(() => RefreshToken.Issue(UserId, " ", Guid.NewGuid(), Now, Lifetime, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), Now, TimeSpan.Zero, null));
    }

    [Fact]
    public void Overlong_ip_address_is_truncated()
    {
        var token = RefreshToken.Issue(UserId, "HASH", Guid.NewGuid(), Now, Lifetime, new string('1', 100));

        Assert.Equal(RefreshToken.MaxIpAddressLength, token.CreatedByIp!.Length);
    }
}
