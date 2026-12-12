using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Application.Bookings;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
    public async Task Owner_lookups_read_committed_sale_while_another_connection_holds_begin_immediate()
    {
        await using var factory = new BusTicketApiFactory();
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var key = NewKey();
        var created = await SendAsync(s.Owner.Client, key, Body(s.Body));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var sale = await ReadAsync<ConnectingPurchaseDto>(created);
        Assert.Equal(("Confirmed", "Succeeded", 1600m), (sale.State, sale.PaymentStatus, sale.Total));
        Assert.Equal(2, sale.Legs.Count);
        Assert.All(sale.Legs, leg => Assert.Equal(2, leg.Booking!.Tickets.Count));
        var detail = $"{Path}/{sale.PurchaseId}";

        await using var writer = new SqliteConnection($"Data Source={factory.DatabaseFilePath}");
        await writer.OpenAsync(Ct);
        await using var command = writer.CreateCommand();
        command.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", await command.ExecuteScalarAsync(Ct));
        command.CommandText = "PRAGMA data_version";
        var version = await command.ExecuteScalarAsync(Ct);
        await using (var tx = writer.BeginTransaction(deferred: false)) // BEGIN IMMEDIATE
        {
            command.Transaction = tx;
            command.CommandText = "UPDATE ConnectingPurchases SET Total = 1";
            Assert.Equal(1, await command.ExecuteNonQueryAsync(Ct));
            foreach (var response in new[] { await s.Owner.Client.GetAsync(detail, Ct), await SendAsync(s.Owner.Client, key) })
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.True(response.Headers.CacheControl?.NoStore);
                Assert.Equal(await created.Content.ReadAsStringAsync(Ct), await response.Content.ReadAsStringAsync(Ct));
            }
            await tx.RollbackAsync(Ct);
        }
        command.Transaction = null;
        command.CommandText = "PRAGMA data_version";
        Assert.Equal(version, await command.ExecuteScalarAsync(Ct));
        Assert.Equal((1, 0), (factory.Payments.ChargeCount, factory.Payments.RefundCount));

        async Task CheckAccessAsync(HttpClient client, HttpStatusCode expected)
        {
            Assert.Equal(expected, (await client.GetAsync(detail, Ct)).StatusCode);
            Assert.Equal(expected, (await SendAsync(client, key)).StatusCode);
        }
        await CheckAccessAsync(s.Other.Client, HttpStatusCode.NotFound);
        await CheckAccessAsync(factory.CreateClient(), HttpStatusCode.Unauthorized);
        await CheckAccessAsync((await FleetTestHelpers.CompanyAdminAsync(factory)).Client, HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Owner.Client.GetAsync($"{Path}/{Guid.NewGuid()}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(s.Owner.Client, NewKey())).StatusCode);
    }

    private sealed class ReadBarrier(string table) : DbCommandInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Armed { get; set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Armed && command.CommandText.Contains($"FROM \"{table}\"", StringComparison.Ordinal) && Reached.TrySetResult())
                await Resume.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class SnapshotFactory(ReadBarrier barrier) : BusTicketApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(barrier)));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Lookup_keeps_one_snapshot_across_confirmation_or_refund(bool byKey, bool refund)
    {
        // Pause after the purchase or the first leg's tickets have already been materialized.
        var barrier = new ReadBarrier(refund ? "Refunds" : "ConnectingPurchaseLegs");
        await using var factory = new SnapshotFactory(barrier);
        var s = await ConnectingReservationTests.SetupAsync(factory);
        var key = NewKey();
        var client = s.Owner.Client;
        var initial = await SendAsync(client, key, Body(s.Body, refund ? Success : "tok_gateway_error"));
        Assert.Equal(refund ? HttpStatusCode.Created : HttpStatusCode.Accepted, initial.StatusCode);
        var before = await ReadAsync<ConnectingPurchaseDto>(initial);
        Assert.Equal(refund ? "Succeeded" : "Unrecorded", before.PaymentStatus);
        Task<HttpResponseMessage> LookupAsync() => byKey ? SendAsync(client, key) : client.GetAsync($"{Path}/{before.PurchaseId}", Ct);

        barrier.Armed = true;
        var reading = LookupAsync();
        try
        {
            await barrier.Reached.Task.WaitAsync(TimeSpan.FromSeconds(15), Ct);
            if (refund)
                await TicketTestHelpers.CancelTicketAsync(client, before.Legs[0].Booking!.Tickets[0].TicketId);
            else
                Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, key, Body(s.Body))).StatusCode);
        }
        finally
        {
            barrier.Resume.TrySetResult();
        }

        var during = await reading;
        Assert.Equal(HttpStatusCode.OK, during.StatusCode);
        Assert.Equal(await initial.Content.ReadAsStringAsync(Ct), await during.Content.ReadAsStringAsync(Ct));
        var next = await LookupAsync();
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        var after = await ReadAsync<ConnectingPurchaseDto>(next);
        Assert.Equal(before.PurchaseId, after.PurchaseId);
        Assert.Equal(("Confirmed", "Succeeded"), (after.State, after.PaymentStatus));
        Assert.Equal(2, after.Legs.Count);
        Assert.All(after.Legs, leg => Assert.Equal(2, leg.Booking!.Tickets.Count));
        if (refund)
        {
            var ticket = after.Legs[0].Booking!.Tickets[0];
            Assert.Equal(TicketStatusDto.CancelledByPassenger, ticket.Status);
            Assert.Equal(RefundStatusDto.Succeeded, ticket.Refund?.Status);
        }
        Assert.Equal(refund ? (1, 1) : (2, 0), (factory.Payments.ChargeCount, factory.Payments.RefundCount));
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
