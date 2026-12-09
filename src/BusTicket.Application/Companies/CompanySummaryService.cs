using BusTicket.Application.Abstractions;
using BusTicket.Application.Trips;
using BusTicket.Contracts.Companies;
using BusTicket.Contracts.Fleet;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Application.Companies;

public interface ICompanySummaryService
{
    /// <summary>The company panel's first screen, for the caller's own company (CompanyAdmin).</summary>
    Task<CompanySummaryDto> GetAsync(CancellationToken cancellationToken);
}

/// <summary>When a trip is reported as needing sales.</summary>
public static class CompanySummaryRules
{
    public const int LowOccupancyPercent = 30;
    public const int DepartingSoonHours = 48;

    /// <summary>Scheduled, departing within <see cref="DepartingSoonHours"/> hours and less than <see cref="LowOccupancyPercent"/> % full.</summary>
    public static bool NeedsSales(TripStatus status, DateTime departureUtc, int takenSeats, int totalSeats, DateTime nowUtc) =>
        status == TripStatus.Scheduled
        && departureUtc > nowUtc
        && departureUtc <= nowUtc.AddHours(DepartingSoonHours)
        && Occupancy.Percent(takenSeats, totalSeats) < LowOccupancyPercent;
}

/// <summary>
/// Read-only figures for the company panel. The company comes from the token, never from the request (PLAN.md §3),
/// and every query also names it explicitly on top of the company isolation filter. Money is added up here rather
/// than in SQL, because SQLite cannot sum the decimal amounts (they are stored as kuruş through a converter).
/// </summary>
public sealed class CompanySummaryService(IApplicationDbContext db, ICurrentUser currentUser, IClock clock) : ICompanySummaryService
{
    public async Task<CompanySummaryDto> GetAsync(CancellationToken cancellationToken)
    {
        var companyId = currentUser.RequireCompanyId();
        var now = clock.UtcNow;
        var today = TurkeyTime.ToLocalDate(now);
        var todayStartUtc = TurkeyTime.DayRangeUtc(today).StartUtc;

        var companyName = await db.Companies
            .Where(c => c.Id == companyId)
            .Select(c => c.Name)
            .SingleAsync(cancellationToken);
        var trips = db.Trips.AsNoTracking().Where(t => t.CompanyId == companyId);

        var tomorrowEndUtc = TurkeyTime.DayRangeUtc(today.AddDays(1)).EndUtc;
        var departing = trips.Where(t => t.DepartureUtc >= todayStartUtc && t.DepartureUtc < tomorrowEndUtc);
        var departureCount = await departing.CountAsync(cancellationToken);
        var departures = await CompanyTripRows.Query(db, departing)
            .OrderBy(r => r.DepartureUtc)
            .ThenBy(r => r.Id)
            .Take(CompanySummaryDto.MaxDepartures)
            .ToListAsync(cancellationToken);

        return new CompanySummaryDto(
            companyName,
            today,
            await UpcomingWeekAsync(trips, todayStartUtc, TurkeyTime.DayRangeUtc(today.AddDays(6)).EndUtc, cancellationToken),
            await SalesAsync(companyId, TurkeyTime.DayRangeUtc(today.AddDays(-6)).StartUtc, cancellationToken),
            departures.Select(CompanyTripRows.ToDto).ToList(),
            departureCount,
            await AttentionAsync(companyId, trips, now, cancellationToken));
    }

    private static async Task<CompanyUpcomingWeekDto> UpcomingWeekAsync(
        IQueryable<Trip> trips, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var week = await trips
            .Where(t => t.DepartureUtc >= fromUtc && t.DepartureUtc < toUtc)
            .Select(t => new
            {
                t.Status,
                Seats = t.Seats.Count(),
                Taken = t.Seats.Count(s => s.Status != TripSeatStatus.Available),
            })
            .ToListAsync(cancellationToken);

        var scheduled = week.Where(t => t.Status == TripStatus.Scheduled).ToList();
        var seats = scheduled.Sum(t => t.Seats);
        var sold = scheduled.Sum(t => t.Taken);
        return new CompanyUpcomingWeekDto(scheduled.Count, seats, sold, Occupancy.Percent(sold, seats), week.Count - scheduled.Count);
    }

    private async Task<CompanySalesDto> SalesAsync(Guid companyId, DateTime fromUtc, CancellationToken cancellationToken)
    {
        // Every ticket of a confirmed purchase was sold, even if it was cancelled later: its refund is counted apart.
        var prices = await (
                from ticket in db.Tickets
                join booking in db.Bookings on ticket.BookingId equals booking.Id
                join trip in db.Trips on booking.TripId equals trip.Id
                where trip.CompanyId == companyId
                      && booking.Status == BookingStatus.Confirmed
                      && booking.ConfirmedAtUtc >= fromUtc
                select ticket.Price)
            .ToListAsync(cancellationToken);

        // Ticket refunds only: a compensation refund returns a payment whose purchase never got tickets (so never sold).
        var refunds = await (
                from refund in db.Refunds
                join payment in db.Payments on refund.PaymentId equals payment.Id
                join booking in db.Bookings on payment.BookingId equals booking.Id
                join trip in db.Trips on booking.TripId equals trip.Id
                where trip.CompanyId == companyId && refund.TicketId != null && refund.CreatedAtUtc >= fromUtc
                select new { refund.Amount, refund.Status })
            .ToListAsync(cancellationToken);

        var salesAmount = prices.Sum();
        var paidBack = refunds.Where(r => r.Status == RefundStatus.Succeeded).ToList();
        var refundedAmount = paidBack.Sum(r => r.Amount);
        return new CompanySalesDto(
            prices.Count,
            salesAmount,
            paidBack.Count,
            refundedAmount,
            salesAmount - refundedAmount,
            refunds.Count(r => r.Status == RefundStatus.Failed));
    }

    private async Task<CompanyAttentionDto> AttentionAsync(
        Guid companyId, IQueryable<Trip> trips, DateTime now, CancellationToken cancellationToken)
    {
        var soonEndUtc = now.AddHours(CompanySummaryRules.DepartingSoonHours);
        var soon = await CompanyTripRows.Query(
                db, trips.Where(t => t.Status == TripStatus.Scheduled && t.DepartureUtc > now && t.DepartureUtc <= soonEndUtc))
            .OrderBy(r => r.DepartureUtc)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        var needSales = soon
            .Where(r => CompanySummaryRules.NeedsSales(r.Status, r.DepartureUtc, r.TakenSeatCount, r.TotalSeatCount, now))
            .ToList();

        var cancelled = trips.Where(t => t.Status == TripStatus.Cancelled && t.DepartureUtc > now);
        var cancelledCount = await cancelled.CountAsync(cancellationToken);
        var cancelledRows = await CompanyTripRows.Query(db, cancelled)
            .OrderBy(r => r.DepartureUtc)
            .ThenBy(r => r.Id)
            .Take(CompanyAttentionDto.MaxItems)
            .ToListAsync(cancellationToken);

        var buses = await (
                from bus in db.Buses.AsNoTracking()
                join busType in db.BusTypes on bus.BusTypeId equals busType.Id
                where bus.CompanyId == companyId
                orderby bus.PlateNumber
                select new { bus.Id, bus.PlateNumber, bus.BusTypeId, BusTypeName = busType.Name, SeatCount = busType.Seats.Count(), bus.IsActive })
            .ToListAsync(cancellationToken);
        var inactive = buses.Where(b => !b.IsActive).ToList();

        return new CompanyAttentionDto(
            needSales.Take(CompanyAttentionDto.MaxItems).Select(CompanyTripRows.ToDto).ToList(),
            needSales.Count,
            cancelledRows.Select(CompanyTripRows.ToDto).ToList(),
            cancelledCount,
            inactive
                .Take(CompanyAttentionDto.MaxItems)
                .Select(b => new BusDto(b.Id, PlateNumbers.Format(b.PlateNumber), b.BusTypeId, b.BusTypeName, b.SeatCount, b.IsActive))
                .ToList(),
            inactive.Count,
            buses.Count - inactive.Count,
            CompanySummaryRules.LowOccupancyPercent,
            CompanySummaryRules.DepartingSoonHours);
    }
}
