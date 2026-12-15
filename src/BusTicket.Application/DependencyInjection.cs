using BusTicket.Application.Abstractions;
using BusTicket.Application.Audit;
using BusTicket.Application.Auth;
using BusTicket.Application.Bookings;
using BusTicket.Application.Companies;
using BusTicket.Application.Fleet;
using BusTicket.Application.Tickets;
using BusTicket.Application.Trips;
using Microsoft.Extensions.DependencyInjection;

namespace BusTicket.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<ICompanySummaryService, CompanySummaryService>();
        services.AddScoped<IBusTypeService, BusTypeService>();
        services.AddScoped<IBusService, BusService>();
        services.AddScoped<ICityService, CityService>();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<ITripSearchService, TripSearchService>();
        services.AddScoped<IJourneySearchService, JourneySearchService>();
        services.AddScoped<ITripHighlightsService, TripHighlightsService>();
        services.AddScoped<IRefundPolicyService, RefundPolicyService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<ConnectingReservationService>();
        services.AddScoped<ConnectingPurchaseService>();
        services.AddScoped<ConnectingPurchaseRecovery>();
        services.AddScoped<ConnectingPurchaseSettlement>();
        services.AddScoped<IBookingSweeper, BookingSweeper>();
        services.AddSingleton<IPnrGenerator, RandomPnrGenerator>();
        services.AddScoped<RefundExecutor>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<ITripCancellationService, TripCancellationService>();
        services.AddScoped<IAuditLogService, AuditLogService>();

        return services;
    }
}
