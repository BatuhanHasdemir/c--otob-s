using BusTicket.Application.Trips;

namespace BusTicket.Api.Extensions;

internal static class ConnectingTripsExtensions
{
    public static void AddConnectingTrips(this IServiceCollection services)
    {
        services.AddScoped<IConnectingTripSearchService, ConnectingTripSearchService>();
        // The window is shorter than a day, so a trip that leaves the transfer city every day is never matched twice.
        services.AddOptions<ConnectingTripSearchOptions>().BindConfiguration("ConnectingTrips")
            .Validate(o => o.MinimumTransferMinutes >= 1 && o.MinimumTransferMinutes <= o.MaximumTransferMinutes
                && o.MaximumTransferMinutes - o.MinimumTransferMinutes < 1440, "Invalid connecting trip transfer window.")
            .ValidateOnStart();
    }
}
