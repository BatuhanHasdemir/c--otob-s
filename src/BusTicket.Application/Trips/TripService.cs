using System.Globalization;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Common;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Trips;

/// <summary>Company admin use cases for trips. Always scoped to the caller's company.</summary>
public interface ITripService
{
    Task<PagedResult<CompanyTripDto>> ListAsync(CompanyTripQuery query, CancellationToken cancellationToken);

    Task<CompanyTripDto> GetAsync(Guid tripId, CancellationToken cancellationToken);

    /// <summary>A single trip: the same rules as a bulk schedule of one day.</summary>
    Task<CompanyTripDto> CreateAsync(SaveTripRequest request, CancellationToken cancellationToken);

    /// <summary>All or nothing: any bus conflict creates no trip at all.</summary>
    Task<BulkCreateTripsResultDto> CreateBulkAsync(CreateTripsBulkRequest request, CancellationToken cancellationToken);

    /// <summary>Allowed only before any seat is taken; the seats are copied again from the (new) bus.</summary>
    Task<CompanyTripDto> UpdateAsync(Guid tripId, SaveTripRequest request, CancellationToken cancellationToken);

    /// <summary>Allowed only before any seat is taken; afterwards a trip can only be cancelled (phase 6).</summary>
    Task DeleteAsync(Guid tripId, CancellationToken cancellationToken);
}

public sealed class TripService(IApplicationDbContext db, ICurrentUser currentUser, IClock clock) : ITripService
{
    public async Task<PagedResult<CompanyTripDto>> ListAsync(CompanyTripQuery query, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var trips = db.Trips.Where(t => t.CompanyId == companyId);
        if (query.DateFrom is { } from)
        {
            var startUtc = TurkeyTime.DayRangeUtc(from).StartUtc;
            trips = trips.Where(t => t.DepartureUtc >= startUtc);
        }

        if (query.DateTo is { } to)
        {
            var endUtc = TurkeyTime.DayRangeUtc(to).EndUtc;
            trips = trips.Where(t => t.DepartureUtc < endUtc);
        }

        var total = await trips.CountAsync(cancellationToken);
        var rows = await Rows(trips)
            .OrderBy(r => r.DepartureUtc)
            .ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.Size)
            .Take(query.Size)
            .ToListAsync(cancellationToken);

        return new PagedResult<CompanyTripDto>(rows.Select(ToDto).ToList(), query.Page, query.Size, total);
    }

    public async Task<CompanyTripDto> GetAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var row = await Rows(db.Trips.Where(t => t.Id == tripId && t.CompanyId == companyId))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound("Trip not found.");
        return ToDto(row);
    }

    public async Task<CompanyTripDto> CreateAsync(SaveTripRequest request, CancellationToken cancellationToken)
    {
        var schedule = RecurringSchedule.SingleDay(
            request.DepartureDate!.Value, ParseLocalTime(request.LocalDepartureTime), request.DurationMinutes!.Value);
        var trips = await ScheduleAsync(
            request.OriginCityId!.Value, request.DestinationCityId!.Value, request.BusId!.Value, schedule, request.Price!.Value,
            request.ListPrice, cancellationToken);

        return await GetAsync(trips[0].Id, cancellationToken);
    }

    public async Task<BulkCreateTripsResultDto> CreateBulkAsync(CreateTripsBulkRequest request, CancellationToken cancellationToken)
    {
        var schedule = new RecurringSchedule(
            request.DateFrom!.Value,
            request.DateTo!.Value,
            request.DaysOfWeek,
            ParseLocalTime(request.LocalDepartureTime),
            request.DurationMinutes!.Value);
        var trips = await ScheduleAsync(
            request.OriginCityId!.Value, request.DestinationCityId!.Value, request.BusId!.Value, schedule, request.Price!.Value,
            request.ListPrice, cancellationToken);

        var ids = trips.Select(t => t.Id).ToList();
        var rows = await Rows(db.Trips.Where(t => ids.Contains(t.Id)))
            .OrderBy(r => r.DepartureUtc)
            .ToListAsync(cancellationToken);
        return new BulkCreateTripsResultDto(rows.Count, rows.Select(ToDto).ToList());
    }

    public async Task<CompanyTripDto> UpdateAsync(Guid tripId, SaveTripRequest request, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var now = clock.UtcNow;
        var (bus, busType) = await FindBusAsync(request.BusId!.Value, companyId, cancellationToken);
        await EnsureCitiesExistAsync(request.OriginCityId!.Value, request.DestinationCityId!.Value, cancellationToken);
        var slot = TripSchedule.Generate(
            RecurringSchedule.SingleDay(request.DepartureDate!.Value, ParseLocalTime(request.LocalDepartureTime), request.DurationMinutes!.Value),
            TurkeyTime.Zone,
            now)[0];

        // The write lock is taken before the trip is read, so a purchase cannot slip in between
        // the "no seat taken" check and the seat replacement.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var trip = await FindOwnedTripAsync(tripId, companyId, cancellationToken);
        EnsureEditable(trip, now);
        await EnsureNoConflictsAsync(bus.Id, [slot], trip.Id, cancellationToken);

        trip.Reschedule(
            bus, busType, request.OriginCityId!.Value, request.DestinationCityId!.Value, slot, request.Price!.Value, request.ListPrice);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetAsync(trip.Id, cancellationToken);
    }

    public async Task DeleteAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var trip = await FindOwnedTripAsync(tripId, companyId, cancellationToken);
        if (trip.Status != TripStatus.Scheduled)
        {
            throw AppException.Conflict(ErrorCodes.TripUnavailable, "A cancelled trip cannot be deleted.");
        }

        // Bookings (even failed ones) carry payment history, so a trip that has any can only be cancelled.
        if (trip.HasTakenSeats || await db.Bookings.AnyAsync(b => b.TripId == trip.Id, cancellationToken))
        {
            throw AppException.Conflict(ErrorCodes.TripHasSales, "A trip with sold or pending seats can only be cancelled.");
        }

        db.Trips.Remove(trip);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<Trip>> ScheduleAsync(
        int originCityId,
        int destinationCityId,
        Guid busId,
        RecurringSchedule schedule,
        decimal price,
        decimal? listPrice,
        CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var (bus, busType) = await FindBusAsync(busId, companyId, cancellationToken);
        await EnsureCitiesExistAsync(originCityId, destinationCityId, cancellationToken);

        // Pure rules first (dates, past, bus active, cities, price) so the write lock is held briefly.
        var now = clock.UtcNow;
        var slots = TripSchedule.Generate(schedule, TurkeyTime.Zone, now);
        var trips = slots
            .Select(slot => Trip.Schedule(companyId, bus, busType, originCityId, destinationCityId, slot, price, now, listPrice))
            .ToList();

        // BEGIN IMMEDIATE: concurrent requests for the same bus run the conflict check one after the other.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await EnsureNoConflictsAsync(bus.Id, slots, excludeTripId: null, cancellationToken);
        db.Trips.AddRange(trips);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return trips;
    }

    private async Task EnsureNoConflictsAsync(
        Guid busId, IReadOnlyList<TripSlot> slots, Guid? excludeTripId, CancellationToken cancellationToken)
    {
        var windowStart = slots.Min(s => s.DepartureUtc);
        var windowEnd = slots.Max(s => s.ArrivalUtc);

        var existingQuery = db.Trips.Where(t =>
            t.BusId == busId
            && t.Status == TripStatus.Scheduled
            && t.DepartureUtc < windowEnd
            && t.ArrivalUtc > windowStart);
        if (excludeTripId is { } excluded)
        {
            existingQuery = existingQuery.Where(t => t.Id != excluded);
        }

        var existing = await existingQuery
            .Select(t => new { t.DepartureUtc, t.ArrivalUtc })
            .ToListAsync(cancellationToken);

        var conflicts = TripSchedule.FindConflicts(slots, existing.Select(e => (e.DepartureUtc, e.ArrivalUtc)).ToList());
        if (conflicts.Count > 0)
        {
            throw AppException.Conflict(
                ErrorCodes.BusScheduleConflict,
                "The bus is already scheduled at an overlapping time; no trip was created.",
                new Dictionary<string, object?>
                {
                    ["conflictingDates"] = conflicts.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToList(),
                });
        }
    }

    private static void EnsureEditable(Trip trip, DateTime nowUtc)
    {
        if (trip.Status != TripStatus.Scheduled)
        {
            throw AppException.Conflict(ErrorCodes.TripUnavailable, "A cancelled trip cannot be changed.");
        }

        if (trip.DepartureUtc <= nowUtc)
        {
            throw AppException.BusinessRule(ErrorCodes.TripDeparted, "A departed trip cannot be changed.");
        }

        if (trip.HasTakenSeats)
        {
            throw AppException.Conflict(ErrorCodes.TripHasSales, "A trip with sold or pending seats can only be cancelled.");
        }
    }

    private async Task<Trip> FindOwnedTripAsync(Guid tripId, Guid companyId, CancellationToken cancellationToken) =>
        await db.Trips
            .Include(t => t.Seats)
            .SingleOrDefaultAsync(t => t.Id == tripId && t.CompanyId == companyId, cancellationToken)
        ?? throw AppException.NotFound("Trip not found.");

    /// <summary>Another company's bus is reported exactly like a missing one (404).</summary>
    private async Task<(Bus Bus, BusType BusType)> FindBusAsync(Guid busId, Guid companyId, CancellationToken cancellationToken)
    {
        var bus = await db.Buses.SingleOrDefaultAsync(b => b.Id == busId && b.CompanyId == companyId, cancellationToken)
            ?? throw AppException.NotFound("Bus not found.");
        var busType = await db.BusTypes
            .Include(b => b.Seats)
            .SingleAsync(b => b.Id == bus.BusTypeId && b.CompanyId == companyId, cancellationToken);
        return (bus, busType);
    }

    private async Task EnsureCitiesExistAsync(int originCityId, int destinationCityId, CancellationToken cancellationToken)
    {
        var found = await db.Cities.CountAsync(c => c.Id == originCityId || c.Id == destinationCityId, cancellationToken);
        var expected = originCityId == destinationCityId ? 1 : 2;
        if (found != expected)
        {
            throw AppException.NotFound("City not found.");
        }
    }

    private static TimeOnly ParseLocalTime(string value) =>
        TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    private IQueryable<TripRow> Rows(IQueryable<Trip> trips) =>
        from trip in trips
        join bus in db.Buses on trip.BusId equals bus.Id
        join origin in db.Cities on trip.OriginCityId equals origin.Id
        join destination in db.Cities on trip.DestinationCityId equals destination.Id
        select new TripRow
        {
            Id = trip.Id,
            OriginCityId = origin.Id,
            OriginCityName = origin.Name,
            DestinationCityId = destination.Id,
            DestinationCityName = destination.Name,
            BusId = bus.Id,
            BusPlateNumber = bus.PlateNumber,
            DepartureUtc = trip.DepartureUtc,
            ArrivalUtc = trip.ArrivalUtc,
            Price = trip.Price,
            ListPrice = trip.ListPrice,
            Status = trip.Status,
            TotalSeatCount = trip.Seats.Count(),
            TakenSeatCount = trip.Seats.Count(s => s.Status != TripSeatStatus.Available),
        };

    private static CompanyTripDto ToDto(TripRow r) => new(
        r.Id, r.OriginCityId, r.OriginCityName, r.DestinationCityId, r.DestinationCityName, r.BusId,
        PlateNumbers.Format(r.BusPlateNumber), r.DepartureUtc, r.ArrivalUtc, r.Price, r.ListPrice, r.Status.ToDto(),
        r.TotalSeatCount, r.TakenSeatCount);

    /// <summary>Flat projection EF can sort and page in SQL before mapping to the DTO.</summary>
    private sealed class TripRow
    {
        public Guid Id { get; init; }

        public int OriginCityId { get; init; }

        public string OriginCityName { get; init; } = string.Empty;

        public int DestinationCityId { get; init; }

        public string DestinationCityName { get; init; } = string.Empty;

        public Guid BusId { get; init; }

        public string BusPlateNumber { get; init; } = string.Empty;

        public DateTime DepartureUtc { get; init; }

        public DateTime ArrivalUtc { get; init; }

        public decimal Price { get; init; }

        public decimal? ListPrice { get; init; }

        public TripStatus Status { get; init; }

        public int TotalSeatCount { get; init; }

        public int TakenSeatCount { get; init; }
    }
}
