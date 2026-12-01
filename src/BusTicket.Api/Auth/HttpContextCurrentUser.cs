using System.Security.Claims;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;

namespace BusTicket.Api.Auth;

/// <summary>
/// Reads the caller from the validated access token of the current HTTP request.
/// The company id always comes from the token, never from the request body or URL (PLAN.md §3).
/// </summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private HttpContext? HttpContext => httpContextAccessor.HttpContext;

    private ClaimsPrincipal? Principal =>
        HttpContext?.User is { Identity.IsAuthenticated: true } user ? user : null;

    public bool IsAuthenticated => Principal is not null;

    public Guid? UserId => ParseGuid(Principal?.FindFirstValue(AuthClaims.Subject));

    public string? Role => Principal?.FindFirstValue(AuthClaims.Role);

    public Guid? CompanyId => ParseGuid(Principal?.FindFirstValue(AuthClaims.CompanyId));

    public string? IpAddress => HttpContext?.Connection.RemoteIpAddress?.ToString();

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;
}
