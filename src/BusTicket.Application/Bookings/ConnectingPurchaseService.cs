using System.Text.Json;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BusTicket.Application.Bookings;

public sealed class ConnectingPurchaseService(ConnectingReservationService reservations, ConnectingPurchaseRecovery recovery,
    IServiceScopeFactory scopes, IApplicationDbContext db, ICurrentUser user, IBookingService bookings,
    ILogger<ConnectingPurchaseService> logger)
{
    public async Task<(ConnectingPurchaseDto Purchase, bool Replayed)> CreateAsync(string key, CreateConnectingPurchaseRequest body, CancellationToken ct)
    {
        var reservation = await reservations.ReserveAsync(key, new(body.FirstLeg, body.SecondLeg, body.Passengers), ct);
        var id = reservation.PurchaseId;
        if (reservation.State == ConnectingPurchaseState.Pending)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var amount = await db.ConnectingPurchases.Where(p => p.Id == id).Select(p => p.Total).SingleAsync();
                await scope.ServiceProvider.GetRequiredService<IConnectingPaymentGateway>()
                    .ChargeAsync(id, amount, body.PaymentToken, CancellationToken.None);
            }
            catch (Exception)
            {
                // Provider exceptions may contain secret input. Only the operation row decides its outcome.
                logger.LogWarning("Charge result requires reconciliation for purchase {PurchaseId}", id);
            }
        }
        if (reservation.State is ConnectingPurchaseState.Pending or ConnectingPurchaseState.CompensationPending)
        {
            try
            {
                await recovery.ReconcileAsync(id, CancellationToken.None);
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Settlement deferred for purchase {PurchaseId}", id);
            }
        }
        ConnectingPurchaseDto result;
        try
        {
            result = await GetAsync(id, CancellationToken.None);
        }
        catch (Exception ex) when (ex is not AppException)
        {
            throw new AppException(ErrorKind.ServiceUnavailable, "purchase_status_unavailable", "Retry the status lookup.",
                new Dictionary<string, object?> { ["purchaseId"] = id });
        }
        var error = result.State switch
        {
            nameof(ConnectingPurchaseState.Compensated) or nameof(ConnectingPurchaseState.Expired) => ErrorKind.Conflict,
            nameof(ConnectingPurchaseState.Declined) => ErrorKind.PaymentDeclined,
            nameof(ConnectingPurchaseState.CompensationFailed) => ErrorKind.ExternalServiceFailure,
            _ => (ErrorKind?)null,
        };
        if (error.HasValue)
        {
            var details = new Dictionary<string, object?> { ["purchaseId"] = id };
            var json = await Mine.Where(p => p.Id == id).Select(p => p.LegFailureJson).SingleAsync(CancellationToken.None);
            if (json != null && JsonSerializer.Deserialize<SettlementFailure>(json) is { LegIndex: int position } failure)
            {
                details["legIndex"] = position;
                if (failure.SeatNumbers is { Length: > 0 })
                    details["seatNumbers"] = failure.SeatNumbers;
            }
            throw new AppException(error.Value, result.FailureCode!, $"Purchase state is {result.State}.", details);
        }
        return (result, reservation.Replayed);
    }

    private IQueryable<ConnectingPurchase> Mine => db.ConnectingPurchases.AsNoTracking().Where(p => p.UserId == user.UserId);

    public Task<List<ConnectingPurchaseSummary>> ListAsync(CancellationToken ct) =>
        Mine.OrderByDescending(p => p.CreatedUtc).ThenByDescending(p => p.Id)
            .Select(p => new ConnectingPurchaseSummary(p.Id, p.CreatedUtc, p.ExpiresUtc, p.State.ToString(), p.FailureCode, p.Total)).ToListAsync(ct);

    public Task<ConnectingPurchaseDto> ByKeyAsync(string key, CancellationToken ct) =>
        db.ReadSnapshotAsync(() => ReadAsync(Mine.Where(p => p.Key == key), ct), ct);

    public Task<ConnectingPurchaseDto> GetAsync(Guid id, CancellationToken ct) =>
        db.ReadSnapshotAsync(() => ReadAsync(Mine.Where(p => p.Id == id), ct), ct);

    private async Task<ConnectingPurchaseDto> ReadAsync(IQueryable<ConnectingPurchase> query, CancellationToken ct)
    {
        var purchase = await query.SingleOrDefaultAsync(ct) ?? throw AppException.NotFound();
        var id = purchase.Id;
        var rows = await (from leg in db.ConnectingPurchaseLegs.AsNoTracking()
                          join booking in db.Bookings on leg.BookingId equals booking.Id
                          join company in db.Companies on leg.CompanyId equals company.Id
                          where leg.PurchaseId == id && booking.UserId == purchase.UserId
                          orderby leg.Position
                          select new { Leg = leg, booking.TripId, booking.Pnr, Company = company.Name }).ToListAsync(ct);
        var legs = new List<ConnectingPurchaseLegDto>();
        foreach (var row in rows)
        {
            var leg = row.Leg;
            var booking = purchase.State == ConnectingPurchaseState.Confirmed
                ? await bookings.GetByPnrAsync(row.Pnr!, ct) : null;
            legs.Add(new(leg.Position, leg.BookingId, leg.CompanyId, row.Company,
                new(row.TripId, leg.OriginCityId, leg.DestinationCityId, leg.DepartureUtc, leg.ArrivalUtc, leg.UnitPrice), booking));
        }
        var ops = await db.SimulatedPurchaseOperations.AsNoTracking().Where(o => o.PurchaseId == id &&
            o.Kind != PurchaseOperationKind.TicketRefund).ToDictionaryAsync(o => o.Kind, ct);
        var payment = ops.TryGetValue(PurchaseOperationKind.Charge, out var charge)
            ? charge.Succeeded ? "Succeeded" : "Declined" : "Unrecorded";
        var refund = ops.TryGetValue(PurchaseOperationKind.Compensation, out var compensation)
            ? compensation.Succeeded ? "Succeeded" : "Failed"
            : purchase.State == ConnectingPurchaseState.CompensationPending ? "Pending" : "None";
        return new(id, purchase.CreatedUtc, purchase.ExpiresUtc, purchase.State.ToString(), purchase.FailureCode,
            purchase.Total, payment, refund, legs);
    }
}
