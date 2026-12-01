namespace BusTicket.Application.Contracts.Auth;

/// <summary>
/// Returned by register, login, refresh and change-password. The access token is short-lived (JWT);
/// the refresh token is opaque, single-use and rotated on every refresh.
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    UserInfo User);

public sealed record UserInfo(Guid Id, string Email, string FullName, string Role, Guid? CompanyId);
