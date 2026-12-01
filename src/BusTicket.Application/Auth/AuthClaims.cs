namespace BusTicket.Application.Auth;

/// <summary>Claim names carried in the access token (short JWT names; inbound mapping is disabled).</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
    public const string CompanyId = "company_id";
    public const string JwtId = "jti";
}
