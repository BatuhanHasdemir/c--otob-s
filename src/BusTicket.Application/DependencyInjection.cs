using BusTicket.Application.Abstractions;
using BusTicket.Application.Auth;
using BusTicket.Application.Bookings;
using BusTicket.Application.Companies;
using BusTicket.Application.Fleet;
using BusTicket.Application.Trips;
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
        services.AddScoped<ICityService, CityService>();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<ITripSearchService, TripSearchService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IBookingSweeper, BookingSweeper>();
        services.AddSingleton<IPnrGenerator, RandomPnrGenerator>();

        return services;
    }
}
