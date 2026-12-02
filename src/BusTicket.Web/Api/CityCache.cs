using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Api;

/// <summary>The 81 provinces never change while the app runs: loaded once, shared by all pages.</summary>
public sealed class CityCache(BusTicketApi api)
{
    private Task<IReadOnlyList<CityDto>>? _cities;

    public Task<IReadOnlyList<CityDto>> GetAsync()
    {
        var cities = _cities ??= LoadAsync();
        if (cities.IsFaulted || cities.IsCanceled)
        {
            // Do not cache a failure: the next page tries again.
            _cities = null;
        }

        return cities;
    }

    private async Task<IReadOnlyList<CityDto>> LoadAsync()
    {
        var cities = await api.GetCitiesAsync();
        return cities.OrderBy(c => c.Name, StringComparer.Create(Ui.Display.Turkish, ignoreCase: true)).ToList();
    }
}
