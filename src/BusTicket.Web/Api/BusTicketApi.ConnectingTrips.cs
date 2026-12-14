using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Api;

public sealed partial class BusTicketApi
{
    public Task<PagedResult<ConnectingJourneyDto>> SearchConnectingTripsAsync(int origin, int destination,
        DateOnly date, int page, int size, CancellationToken token) =>
        GetAsync<PagedResult<ConnectingJourneyDto>>(QueryString.Build("api/connecting-trips",
            ("originCityId", QueryString.Number(origin)), ("destinationCityId", QueryString.Number(destination)),
            ("date", QueryString.Day(date)), ("page", QueryString.Number(page)), ("size", QueryString.Number(size))), token);
}
