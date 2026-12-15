using BusTicket.Application.Abstractions;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Trips;

public interface IConnectingTripSearchService
{
    Task<PagedResult<ConnectingJourneyDto>> SearchAsync(ConnectingTripSearchQuery query, CancellationToken token);
}

public sealed class ConnectingTripSearchService(IApplicationDbContext db, IClock clock,
    IOptions<ConnectingTripSearchOptions> settings) : IConnectingTripSearchService
{
    public async Task<PagedResult<ConnectingJourneyDto>> SearchAsync(ConnectingTripSearchQuery query, CancellationToken token)
    {
        var now = clock.UtcNow;
        var day = query.Date!.Value;
        if (day < TurkeyTime.ToLocalDate(now))
            return new([], query.Page, query.Size, 0);

        var (start, end) = TurkeyTime.DayRangeUtc(day);
        var eligible = ConnectingTripLegs.Eligible(db, now);
        var first = await ConnectingTripLegs.ReadAsync(db, eligible.Where(t => t.OriginCityId == query.OriginCityId
            && t.DestinationCityId != query.OriginCityId && t.DestinationCityId != query.DestinationCityId
            && t.DepartureUtc >= start && t.DepartureUtc < end), token);
        if (first.Count == 0)
            return new([], query.Page, query.Size, 0);

        var options = settings.Value;
        var hubs = first.Select(t => t.DestinationCityId).Distinct().ToArray();
        var earliest = first.Min(t => t.ArrivalUtc).Ticks + options.MinimumTransferMinutes * TimeSpan.TicksPerMinute;
        if (earliest > DateTime.MaxValue.Ticks)
            return new([], query.Page, query.Size, 0);
        var latest = first.Max(t => t.ArrivalUtc).Ticks + options.MaximumTransferMinutes * TimeSpan.TicksPerMinute;
        var lo = new DateTime(earliest, DateTimeKind.Utc);
        var hi = new DateTime(Math.Min(latest, DateTime.MaxValue.Ticks), DateTimeKind.Utc);
        var second = await ConnectingTripLegs.ReadAsync(db, eligible.Where(t => hubs.Contains(t.OriginCityId)
            && t.DestinationCityId == query.DestinationCityId && t.DepartureUtc >= lo && t.DepartureUtc <= hi), token);

        var matches = ConnectingTripMatcher.Match(first, second, options, token);
        return new(matches.Skip((query.Page - 1) * query.Size).Take(query.Size).ToList(), query.Page, query.Size, matches.Count);
    }
}
