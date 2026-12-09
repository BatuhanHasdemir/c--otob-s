using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Api;

/// <summary>
/// The highlights of what is on sale (phase 15), shared by the home page's sections and the footer of every passenger
/// page, so that one request serves both. Fares and free seats change while the app is open, so an answer is kept for
/// <see cref="Lifetime"/> only; a failure is not kept at all.
/// </summary>
public sealed class HighlightsCache(BusTicketApi api, TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private Task<TripHighlightsDto>? _highlights;
    private DateTimeOffset _loadedAt;

    public Task<TripHighlightsDto> GetAsync()
    {
        var now = time.GetUtcNow();
        if (_highlights is null || _highlights.IsFaulted || _highlights.IsCanceled || now - _loadedAt >= Lifetime)
        {
            _loadedAt = now;
            _highlights = api.GetTripHighlightsAsync();
        }

        return _highlights;
    }
}
