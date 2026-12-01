using BusTicket.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }
}
