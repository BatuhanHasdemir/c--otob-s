using System.Security.Claims;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using Microsoft.AspNetCore.Authorization;

namespace BusTicket.Api.Auth;

/// <summary>The caller is still an active admin of an active company (checked against the database).</summary>
public sealed class ActiveCompanyAdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Access tokens live for 15 minutes and cannot be revoked. Checking the database on every company
/// request means a deactivated admin, or the admins of a closed company, lose access at once
/// instead of when their token expires.
/// </summary>
public sealed class ActiveCompanyAdminHandler(IIdentityService identity)
    : AuthorizationHandler<ActiveCompanyAdminRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ActiveCompanyAdminRequirement requirement)
    {
        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;

        if (Guid.TryParse(context.User.FindFirstValue(AuthClaims.Subject), out var userId)
            && Guid.TryParse(context.User.FindFirstValue(AuthClaims.CompanyId), out var companyId)
            && await identity.IsActiveCompanyAdminAsync(userId, companyId, cancellationToken))
        {
            context.Succeed(requirement);
        }
    }
}
