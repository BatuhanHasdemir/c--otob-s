using BusTicket.Application.Auth;

namespace BusTicket.Application.Abstractions;

/// <summary>Creates signed, short-lived access tokens (JWT).</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(AuthUser user);
}

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);
