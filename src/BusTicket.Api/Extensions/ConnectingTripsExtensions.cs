using BusTicket.Application.Trips;

namespace BusTicket.Api.Extensions;

internal static class ConnectingTripsExtensions
{
    public static void AddConnectingTrips(this IServiceCollection services)
    {
        services.AddScoped<IConnectingTripSearchService, ConnectingTripSearchService>();
        services.AddOptions<ConnectingTripSearchOptions>().BindConfiguration("ConnectingTrips")
            .Validate(o => o.MinimumTransferMinutes >= 1 && o.MaximumTransferMinutes <= 1440
                && o.MinimumTransferMinutes <= o.MaximumTransferMinutes, "Invalid connecting trip transfer window.")
            .ValidateOnStart();
    }
}
