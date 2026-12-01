using BusTicket.Api.Auth;
using BusTicket.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicket.IntegrationTests.Infrastructure;

public sealed record CurrentUserView(bool IsAuthenticated, Guid? UserId, string? Role, Guid? CompanyId);

/// <summary>
/// Test-only endpoints guarded by each policy. Real company/admin endpoints arrive in later phases;
/// these prove the policies, the deny-by-default rule and <see cref="ICurrentUser"/> today.
/// </summary>
[ApiController]
[Route("test/auth")]
public sealed class AuthorizationTestController(ICurrentUser currentUser) : ControllerBase
{
    /// <summary>No authorization attribute at all: must still require a signed-in user.</summary>
    [HttpGet("default")]
    public CurrentUserView Default() => Describe();

    [HttpGet("passenger")]
    [Authorize(Policy = Policies.Passenger)]
    public CurrentUserView Passenger() => Describe();

    [HttpGet("company")]
    [Authorize(Policy = Policies.CompanyAdmin)]
    public CurrentUserView Company() => Describe();

    [HttpGet("platform")]
    [Authorize(Policy = Policies.PlatformAdmin)]
    public CurrentUserView Platform() => Describe();

    private CurrentUserView Describe() =>
        new(currentUser.IsAuthenticated, currentUser.UserId, currentUser.Role, currentUser.CompanyId);
}
