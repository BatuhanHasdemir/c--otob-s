using BusTicket.Application.Abstractions;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;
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
        var eligible = db.Trips.AsNoTracking().IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .Where(t => t.Status == TripStatus.Scheduled && t.DepartureUtc > now
                && t.Seats.Any(s => s.Status == TripSeatStatus.Available));
        var first = await ReadAsync(eligible.Where(t => t.OriginCityId == query.OriginCityId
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
        var second = await ReadAsync(eligible.Where(t => hubs.Contains(t.OriginCityId)
            && t.DestinationCityId == query.DestinationCityId && t.DepartureUtc >= lo && t.DepartureUtc <= hi), token);

        var matches = ConnectingTripMatcher.Match(first, second, options, token);
        return new(matches.Skip((query.Page - 1) * query.Size).Take(query.Size).ToList(), query.Page, query.Size, matches.Count);
    }

    private async Task<List<ConnectingTripLegDto>> ReadAsync(IQueryable<Trip> trips, CancellationToken token)
    {
        var projection =
            from t in trips
            join c in db.Companies on t.CompanyId equals c.Id
            join origin in db.Cities on t.OriginCityId equals origin.Id
            join dest in db.Cities on t.DestinationCityId equals dest.Id
            where c.IsActive
            select new ConnectingTripLegDto(t.Id, c.Name, origin.Id, origin.Name, dest.Id, dest.Name,
                t.DepartureUtc, t.ArrivalUtc, t.Price, t.Seats.Count(s => s.Status == TripSeatStatus.Available));
        var rows = await projection.Take(ConnectingTripSearchOptions.CandidateLimit + 1).ToListAsync(token);
        if (rows.Count > ConnectingTripSearchOptions.CandidateLimit)
            throw ConnectingTripSearchOptions.LimitExceeded();
        return rows;
    }
}
