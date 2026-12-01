using BusTicket.Application.Auth;
using BusTicket.Application.Companies;
using BusTicket.Application.Fleet;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IBusTypeService, BusTypeService>();
        services.AddScoped<IBusService, BusService>();

        return services;
    }
}
