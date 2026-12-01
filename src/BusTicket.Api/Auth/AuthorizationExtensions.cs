using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;

namespace BusTicket.Api.Auth;

/// <summary>Policy names used with <c>[Authorize(Policy = ...)]</c>.</summary>
public static class Policies
{
    public const string Passenger = "Passenger";

    /// <summary>CompanyAdmin role and a <c>company_id</c> claim: company endpoints are always scoped by the token.</summary>
    public const string CompanyAdmin = "CompanyAdmin";

    public const string PlatformAdmin = "PlatformAdmin";
}

public static class AuthorizationExtensions
{
    public static IServiceCollection AddApiAuthorization(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Passenger, policy => policy.RequireRole(Roles.Passenger))
            .AddPolicy(Policies.CompanyAdmin, policy => policy
                .RequireRole(Roles.CompanyAdmin)
                .RequireClaim(AuthClaims.CompanyId))
            .AddPolicy(Policies.PlatformAdmin, policy => policy.RequireRole(Roles.PlatformAdmin));

        return services;
    }
}
