using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BusTicket.Infrastructure.Identity;

/// <summary>Creates HS256-signed access tokens with the claims listed in PLAN.md §7.</summary>
public sealed class JwtAccessTokenIssuer(IOptions<JwtOptions> options, IClock clock) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(AuthUser user)
    {
        var jwt = options.Value;
        var now = clock.UtcNow;
        var expires = now.AddMinutes(jwt.AccessTokenMinutes);

        var claims = new Dictionary<string, object>
        {
            [AuthClaims.Subject] = user.Id.ToString(),
            [AuthClaims.Email] = user.Email,
            [AuthClaims.Name] = user.FullName,
            [AuthClaims.Role] = user.Role,
            [AuthClaims.JwtId] = Guid.NewGuid().ToString(),
        };
        if (user.CompanyId is { } companyId)
        {
            claims[AuthClaims.CompanyId] = companyId.ToString();
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Claims = claims,
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        };

        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }
}
