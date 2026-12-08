using BusTicket.Web.Ui;

namespace BusTicket.Web.Api;

/// <summary>
/// The routes on sale, shared by the search box of every page (phase 12). Companies add and cancel trips while the app
/// is open, so an answer is kept for <see cref="Lifetime"/> only; a failure is not kept at all.
/// </summary>
public sealed class RouteNetworkCache(BusTicketApi api, TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private Task<RouteNetwork>? _network;
    private DateTimeOffset _loadedAt;

    public Task<RouteNetwork> GetAsync()
    {
        var now = time.GetUtcNow();
        if (_network is null || _network.IsFaulted || _network.IsCanceled || now - _loadedAt >= Lifetime)
        {
            _loadedAt = now;
            _network = LoadAsync();
        }

        return _network;
    }

    private async Task<RouteNetwork> LoadAsync() => RouteNetwork.From(await api.GetRouteConnectionsAsync());
}
