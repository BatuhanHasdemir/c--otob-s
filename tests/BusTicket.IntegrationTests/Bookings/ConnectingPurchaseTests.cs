using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Application.Bookings;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Bookings;

public sealed class ConnectingPurchaseTests
{
    private const string Path = "/api/connecting-purchases";

    private static CreateConnectingPurchaseRequest Body(ConnectingReservationRequest reservation, string token = Success) =>
        new(reservation.FirstLeg, reservation.SecondLeg,
            [new("  Ada Kaya ", GenderDto.Female, 2, 1), new("Ela Can", GenderDto.Female, 1, 2)], token);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string key, CreateConnectingPurchaseRequest? body = null)
    {
        using var message = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, body == null ? Path + "/by-key" : Path);
        message.Headers.Add("Idempotency-Key", key);
        if (body != null)
            message.Content = JsonContent.Create(body, options: Json);
        return await client.SendAsync(message, Ct);
    }

    private static async Task RecoverAsync(BusTicketApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ConnectingPurchaseRecovery>().SweepOnceAsync(Ct);
    }

    [Fact]
    public async Task Concurrent_posts_confirm_two_crossed_seat_maps_with_one_charge()
    {
        await using var factory = new BusTicketApiFactory();
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var body = Body(s.Body);
        var key = NewKey();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.Payments.DuringNextCharge(_ => { entered.SetResult(); return release.Task.WaitAsync(Ct); });
        factory.Pnrs.Enqueue("ABCDEF", "ABCDEF", "GHJKLM");
        var first = SendAsync(s.Owner.Client, key, body);
        await entered.Task.WaitAsync(Ct);
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(s.Owner.Client, key, body)).StatusCode);
        }
        finally
        {
            release.SetResult();
        }
        var response = await first;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var sale = await ReadAsync<ConnectingPurchaseDto>(response);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal(1600m, sale.Total);
        Assert.Equal(new[] { "ABCDEF", "GHJKLM" }, sale.Legs.Select(l => l.Booking!.Pnr));
        Assert.Equal(new[] { "Ela Can", "Ada Kaya", "Ada Kaya", "Ela Can" },
            sale.Legs.SelectMany(l => l.Booking!.Tickets.OrderBy(t => t.SeatNumber)).Select(t => t.PassengerName));
        await QueryAsync(factory, async db =>
        {
            var charge = await db.SimulatedPurchaseOperations.SingleAsync(Ct);
            var allocations = await (from l in db.ConnectingPurchaseLegs join p in db.Payments on l.AllocationPaymentId equals p.Id
                orderby l.Position select new { l.CompanyId, Child = l.BookingId, p.BookingId, p.Amount, p.GatewayReference }).ToListAsync(Ct);
            Assert.Equal(2, allocations.Select(a => a.CompanyId).Distinct().Count());
            Assert.Equal(new[] { 600m, 1000m }, allocations.Select(a => a.Amount));
            Assert.Equal(charge.Amount, allocations.Sum(a => a.Amount));
            Assert.All(allocations, a => { Assert.Equal(a.Child, a.BookingId); Assert.Equal(charge.Reference, a.GatewayReference); });
            return true;
        });
        var replay = await SendAsync(s.Owner.Client, key, body with { PaymentToken = "tok_declined" });
        Assert.Equal("true", replay.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(s.Owner.Client, key, body with { Passengers = [body.Passengers[0]] })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(s.Other.Client, key)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Other.Client.GetAsync(response.Headers.Location, Ct)).StatusCode);
        Assert.Empty(await GetAsync<List<ConnectingPurchaseSummary>>(s.Other.Client, Path));
        Assert.Single(await GetAsync<List<ConnectingPurchaseSummary>>(s.Owner.Client, Path));
        Assert.Empty(await GetAsync<List<BookingDto>>(s.Owner.Client, "/api/bookings"));
        Assert.Equal(sale.Legs[0].BookingId, (await GetAsync<BookingDto>(s.Owner.Client, "/api/bookings/ABCDEF")).BookingId);
    }

    [Theory]
    [InlineData("tok_declined", HttpStatusCode.PaymentRequired, "Declined")]
    [InlineData("tok_gateway_error", HttpStatusCode.Accepted, "Pending")]
    public async Task Rejection_and_unknown_result_have_distinct_replay_contracts(string token, HttpStatusCode expected, string state)
    {
        await using var factory = new BusTicketApiFactory();
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var key = NewKey();
        var body = Body(s.Body, token);
        var response = await SendAsync(s.Owner.Client, key, body);
        Assert.Equal(expected, response.StatusCode);
        var status = await ReadAsync<ConnectingPurchaseDto>(await SendAsync(s.Owner.Client, key));
        Assert.Equal(state, status.State);
        Assert.Equal(state == "Pending" ? 4 : 0, await QueryAsync(factory, db => db.TripSeats.CountAsync(x => x.BookingId != null, Ct)));
        Assert.Equal(state == "Pending" ? 0 : 1, await QueryAsync(factory, db => db.SimulatedPurchaseOperations.CountAsync(Ct)));
        Assert.Equal(state == "Pending" ? HttpStatusCode.OK : expected,
            (await SendAsync(s.Owner.Client, key, body with { PaymentToken = Success })).StatusCode);
        Assert.Equal(state == "Pending" ? 2 : 1, factory.Payments.ChargeCount);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Conflict, false)]
    [InlineData(true, HttpStatusCode.BadGateway, false)]
    [InlineData(false, HttpStatusCode.Conflict, true)]
    public async Task Invalid_second_leg_requires_one_full_compensation(bool rejectRefund, HttpStatusCode expected, bool releaseSeat)
    {
        await using var factory = new BusTicketApiFactory();
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var body = Body(s.Body);
        var key = NewKey();
        factory.Payments.RejectRefunds = rejectRefund;
        factory.Payments.DuringNextCharge(_ => QueryAsync(factory, async db =>
        {
            if (releaseSeat)
            {
                var seat = await db.TripSeats.SingleAsync(x => x.TripId == body.SecondLeg.TripId && x.SeatNumber == 2, Ct);
                seat.Release(seat.BookingId!.Value);
                return await db.SaveChangesAsync(Ct);
            }
            var trip = await db.Trips.IgnoreQueryFilters().SingleAsync(t => t.Id == body.SecondLeg.TripId, Ct);
            trip.Cancel(factory.Clock.UtcNow);
            return await db.SaveChangesAsync(Ct);
        }));
        var response = await SendAsync(s.Owner.Client, key, body);
        Assert.Equal(expected, response.StatusCode);
        var replay = await SendAsync(s.Owner.Client, key, body);
        Assert.Equal(expected, replay.StatusCode);
        var status = await ReadAsync<ConnectingPurchaseDto>(await SendAsync(s.Owner.Client, key));
        foreach (var error in new[] { response, replay })
        {
            using var json = JsonDocument.Parse(await error.Content.ReadAsStringAsync(Ct));
            var problem = json.RootElement;
            Assert.Equal(status.PurchaseId, problem.GetProperty("purchaseId").GetGuid());
            Assert.Equal(status.FailureCode, problem.GetProperty("code").GetString());
            Assert.Equal(2, problem.GetProperty("legIndex").GetInt32());
            if (releaseSeat)
                Assert.Equal([2], problem.GetProperty("seatNumbers").EnumerateArray().Select(x => x.GetInt32()));
            else
                Assert.False(problem.TryGetProperty("seatNumbers", out _));
        }
        Assert.Equal(rejectRefund ? "CompensationFailed" : "Compensated", status.State);
        Assert.Equal(1, factory.Payments.ChargeCount);
        Assert.Equal(1, factory.Payments.RefundCount);
        await QueryAsync(factory, async db =>
        {
            var charge = await db.SimulatedPurchaseOperations.SingleAsync(o => o.Kind == PurchaseOperationKind.Charge, Ct);
            var refund = await db.SimulatedPurchaseOperations.SingleAsync(o => o.Kind == PurchaseOperationKind.Compensation, Ct);
            Assert.Equal(charge.Id, refund.ChargeId);
            Assert.Equal(charge.Amount, refund.Amount);
            Assert.Equal(2, await db.Bookings.CountAsync(b => b.Status == BookingStatus.Failed, Ct));
            Assert.False(await db.Payments.AnyAsync(Ct));
            Assert.False(await db.Tickets.AnyAsync(Ct));
            Assert.False(await db.TripSeats.AnyAsync(s => s.BookingId != null, Ct));
            return true;
        });
    }

    [Fact]
    public async Task Delayed_charge_cannot_write_after_recovery_expires_both_children()
    {
        await using var factory = new BusTicketApiFactory();
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var key = NewKey();
        var body = Body(s.Body);
        factory.Payments.DuringNextCharge(async _ =>
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(3));
            await Task.WhenAll(RecoverAsync(factory), SendAsync(s.Owner.Client, key, body));
        });
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(s.Owner.Client, key, body)).StatusCode);
        Assert.Equal(1, factory.Payments.ChargeCount);
        Assert.Equal(0, await QueryAsync(factory, db => db.SimulatedPurchaseOperations.CountAsync(Ct)));
        Assert.Equal(0, await QueryAsync(factory, db => db.TripSeats.CountAsync(x => x.BookingId != null, Ct)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Charge_timestamp_must_precede_expiration_even_when_the_prior_check_passed(int offsetMs)
    {
        await using var factory = new BusTicketApiFactory();
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var key = NewKey();
        var body = Body(s.Body);
        var paid = offsetMs < 0;
        factory.Payments.RejectRefunds = !paid;
        factory.Payments.DuringNextCharge(async _ =>
        {
            var expires = await QueryAsync(factory, db => db.ConnectingPurchases.Select(p => p.ExpiresUtc).SingleAsync(Ct));
            // Inside the write transaction: eligibility, then operation time. TX-2 sees expiration.
            var reads = 0;
            factory.Clock.ReadUtc = () => Interlocked.Increment(ref reads) switch
            {
                1 => expires.AddMilliseconds(-1),
                2 => expires.AddMilliseconds(offsetMs),
                _ => expires.AddMilliseconds(Math.Max(0, offsetMs)),
            };
        });

        var response = await SendAsync(s.Owner.Client, key, body);
        var replay = await SendAsync(s.Owner.Client, key, body);
        var status = await ReadAsync<ConnectingPurchaseDto>(await SendAsync(s.Owner.Client, key));
        Assert.Equal(paid ? "Compensated" : "Expired", status.State);
        foreach (var result in new[] { response, replay })
        {
            Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
            using var problem = JsonDocument.Parse(await result.Content.ReadAsStringAsync(Ct));
            Assert.Equal(ErrorCodes.BookingExpired, problem.RootElement.GetProperty("code").GetString());
            Assert.Equal(status.PurchaseId, problem.RootElement.GetProperty("purchaseId").GetGuid());
        }
        Assert.Equal(1, factory.Payments.ChargeCount);
        Assert.Equal(paid ? 1 : 0, factory.Payments.RefundCount);
        await QueryAsync(factory, async db =>
        {
            var purchase = await db.ConnectingPurchases.SingleAsync(Ct);
            Assert.Equal(paid ? ConnectingPurchaseState.Compensated : ConnectingPurchaseState.Expired, purchase.State);
            Assert.Equal(2, await db.Bookings.CountAsync(b => b.Status == BookingStatus.Failed && b.Pnr == null, Ct));
            Assert.False(await db.TripSeats.AnyAsync(x => x.BookingId != null || x.Status != TripSeatStatus.Available, Ct));
            Assert.False(await db.Payments.AnyAsync(Ct));
            Assert.False(await db.ConnectingPurchaseLegs.AnyAsync(l => l.AllocationPaymentId != null, Ct));
            Assert.False(await db.Tickets.AnyAsync(Ct));
            var operations = await db.SimulatedPurchaseOperations.ToListAsync(Ct);
            if (!paid)
            {
                Assert.Empty(operations);
                return true;
            }
            Assert.Equal(2, operations.Count);
            var charge = Assert.Single(operations, o => o.Kind == PurchaseOperationKind.Charge);
            var refund = Assert.Single(operations, o => o.Kind == PurchaseOperationKind.Compensation);
            Assert.True(charge.Succeeded);
            Assert.Equal(purchase.ExpiresUtc.AddMilliseconds(-1), charge.CreatedUtc);
            Assert.Equal(purchase.Total, charge.Amount);
            Assert.True(refund.Succeeded);
            Assert.Equal(charge.Id, refund.ChargeId);
            Assert.Equal(charge.Amount, refund.Amount);
            return true;
        });
    }

    [Theory]
    [InlineData("after-reservation")]
    [InlineData("before-charge-commit")]
    [InlineData("before-second-confirm")]
    [InlineData("after-confirm-commit")]
    [InlineData("after-compensation-commit")]
    public async Task Fresh_host_recovers_only_durable_effects(string interruption)
    {
        using var database = new TempSqliteDatabase();
        var key = NewKey();
        string token;
        CreateConnectingPurchaseRequest body;
        await using (var first = new BusTicketApiFactory(database))
        {
            var s = await ConnectingReservationTests.SetupAsync(first);
            token = s.Owner.Auth.AccessToken;
            body = Body(s.Body);
            if (interruption == "before-charge-commit")
                await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync(
                    "CREATE TRIGGER stop_charge BEFORE INSERT ON SimulatedPurchaseOperations BEGIN SELECT RAISE(ABORT,'interrupted'); END", Ct));
            if (interruption == "after-reservation")
                first.Payments.DuringNextCharge(_ => throw new IOException("interrupted"));
            if (interruption is "before-second-confirm" or "after-compensation-commit")
                first.Pnrs.Enqueue(Enumerable.Repeat("ABCDEF", 11).ToArray());
            var response = await SendAsync(s.Owner.Client, key, body);
            Assert.Equal(interruption == "after-confirm-commit" ? HttpStatusCode.Created : HttpStatusCode.Accepted, response.StatusCode);
            if (interruption == "before-charge-commit")
                await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER stop_charge", Ct));
            if (interruption is "before-second-confirm" or "after-compensation-commit")
            {
                Assert.Equal(0, await QueryAsync(first, db => db.Tickets.CountAsync(Ct)));
                Assert.Equal(0, await QueryAsync(first, db => db.Bookings.CountAsync(b => b.Status == BookingStatus.Confirmed, Ct)));
                Assert.Equal(1, await QueryAsync(first, db => db.SimulatedPurchaseOperations.CountAsync(Ct)));
            }
            if (interruption == "after-compensation-commit")
            {
                first.Clock.Advance(TimeSpan.FromMinutes(3));
                await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync(
                    "CREATE TRIGGER stop_finish BEFORE UPDATE ON ConnectingPurchases WHEN NEW.State='Compensated' BEGIN SELECT RAISE(ABORT,'interrupted'); END", Ct));
                await RecoverAsync(first);
                Assert.Equal(ConnectingPurchaseState.CompensationPending, await QueryAsync(first, db => db.ConnectingPurchases.Select(p => p.State).SingleAsync(Ct)));
                Assert.Equal(2, await QueryAsync(first, db => db.SimulatedPurchaseOperations.CountAsync(Ct)));
                await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER stop_finish", Ct));
            }
        }
        await using var second = new BusTicketApiFactory(database);
        var client = second.CreateAuthenticatedClient(token);
        await RecoverAsync(second);
        var status = await ReadAsync<ConnectingPurchaseDto>(await SendAsync(client, key));
        bool compensate = interruption == "after-compensation-commit";
        bool needsToken = interruption is "after-reservation" or "before-charge-commit";
        Assert.Equal(compensate ? "Compensated" : needsToken ? "Pending" : "Confirmed", status.State);
        Assert.Equal(compensate ? HttpStatusCode.Conflict : HttpStatusCode.OK, (await SendAsync(client, key, body)).StatusCode);
        Assert.Equal(needsToken ? 1 : 0, second.Payments.ChargeCount);
        Assert.Equal(0, second.Payments.RefundCount);
        var operations = await QueryAsync(second, db => db.SimulatedPurchaseOperations.ToListAsync(Ct));
        Assert.Equal(compensate ? 2 : 1, operations.Count);
        Assert.All(operations, o => { Assert.True(o.Succeeded); Assert.Equal(1600m, o.Amount); });
        Assert.Equal(compensate ? 0 : 4, await QueryAsync(second, db => db.Tickets.CountAsync(Ct)));
    }
}
