using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Contracts.Audit;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Trips;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuditTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Tickets;

public sealed class ConnectingRefundTests
{
    private sealed record Sale(HttpClient Owner, HttpClient Other, HttpClient A, HttpClient B, ConnectingPurchaseDto Purchase)
    {
        public BookingDto First => Purchase.Legs[0].Booking!;
        public BookingDto Second => Purchase.Legs[1].Booking!;
    }

    private static async Task<Sale> BuyPairAsync(BusTicketApiFactory factory)
    {
        var a = (await CompanyAdminAsync(factory)).Client;
        var b = (await CompanyAdminAsync(factory)).Client;
        var owner = (await PassengerAsync(factory)).Client;
        var other = (await PassengerAsync(factory)).Client;
        var day = InDays(2);
        var first = await CreateTripAsync(a, TripRequest((await CreateFleetAsync(a)).Bus.Id, day,
            durationMinutes: 60, price: 300.05m));
        var second = await CreateTripAsync(b, TripRequest((await CreateFleetAsync(b)).Bus.Id, day,
            "13:30", 6, 35, 60, 500m));
        static ReviewedLeg Leg(CompanyTripDto t) =>
            new(t.Id, t.OriginCityId, t.DestinationCityId, t.DepartureUtc, t.ArrivalUtc, t.Price);
        var request = new CreateConnectingPurchaseRequest(Leg(first), Leg(second),
            [new("Ada Kaya", GenderDto.Female, 1, 2), new("Ela Can", GenderDto.Female, 2, 1)], Success);
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/connecting-purchases")
        {
            Content = JsonContent.Create(request, options: Json),
        };
        message.Headers.Add("Idempotency-Key", NewKey());
        var response = await owner.SendAsync(message, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return new(owner, other, a, b, await ReadAsync<ConnectingPurchaseDto>(response));
    }

    private static async Task RecoverAsync(BusTicketApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ConnectingPurchaseRecovery>().SweepOnceAsync(Ct);
    }

    private static async Task CheckLedgerAsync(BusTicketApiFactory factory, int count, decimal total)
    {
        await QueryAsync(factory, async db =>
        {
            var ops = await db.SimulatedPurchaseOperations.ToListAsync(Ct);
            var charge = Assert.Single(ops, o => o.Kind == PurchaseOperationKind.Charge);
            var refunds = ops.Where(o => o.Kind == PurchaseOperationKind.TicketRefund).ToList();
            Assert.Equal(count + 1, ops.Count);
            Assert.Equal(count, refunds.Count);
            Assert.Equal(total, refunds.Where(o => o.Succeeded).Sum(o => o.Amount));
            Assert.True(total <= charge.Amount);
            var legs = await db.ConnectingPurchaseLegs.ToListAsync(Ct);
            var payments = await db.Payments.ToListAsync(Ct);
            var rows = await db.Refunds.ToListAsync(Ct);
            var tickets = await db.Tickets.ToListAsync(Ct);
            Assert.Equal(charge.Amount, legs.Sum(l => payments.Single(p => p.Id == l.AllocationPaymentId).Amount));
            foreach (var leg in legs)
            {
                var payment = Assert.Single(payments, p => p.Id == leg.AllocationPaymentId);
                Assert.Equal((leg.BookingId, charge.Reference), (payment.BookingId, payment.GatewayReference));
                var instructions = rows.Where(r => r.PaymentId == payment.Id).ToList();
                Assert.True(instructions.Sum(r => r.Amount) <= payment.Amount);
                foreach (var row in instructions)
                {
                    Assert.Equal(leg.BookingId, tickets.Single(t => t.Id == row.TicketId).BookingId);
                    var op = Assert.Single(refunds, o => o.BusinessKey == row.Id);
                    Assert.Equal((charge.PurchaseId, (Guid?)charge.Id, row.Amount), (op.PurchaseId, op.ChargeId, op.Amount));
                    Assert.Equal(op.Succeeded ? RefundStatus.Succeeded : RefundStatus.Failed, row.Status);
                }
            }
            return true;
        });
    }

    [Theory]
    [InlineData(0, 720, 90, 27005)]
    [InlineData(0, 719, 50, 15003)]
    [InlineData(0, 120, 50, 15003)]
    [InlineData(0, 119, 0, 0)]
    [InlineData(1, 120, 50, 25000)]
    public async Task Passenger_rate_and_release_apply_only_to_selected_ticket(int index, int minutes, int rate, int kurus)
    {
        await using var factory = new BusTicketApiFactory();
        var sale = await BuyPairAsync(factory);
        var leg = sale.Purchase.Legs[index];
        factory.Clock.ReadUtc = () => leg.Trip.DepartureUtc.AddMinutes(-minutes);
        Assert.NotNull(leg.Booking);
        Assert.NotNull(leg.Booking.Pnr);
        var id = leg.Booking.Seat(1).TicketId;
        var quote = await ReadAsync<RefundQuoteDto>(await GetQuoteAsync(sale.Owner, id));
        var result = await CancelTicketAsync(sale.Owner, id);
        Assert.Equal((rate, kurus / 100m), (quote.RatePercent, quote.RefundAmount));
        Assert.Equal((rate, kurus / 100m), (result.RatePercent, result.RefundAmount));
        Assert.Equal(rate > 0, result.Refund != null);
        Assert.Equal(HttpStatusCode.Conflict, (await PostCancelTicketAsync(sale.Owner, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await GetPdfAsync(sale.Owner, id)).StatusCode);
        var other = sale.Purchase.Legs[1 - index].Booking!;
        Assert.Equal(HttpStatusCode.OK, (await GetPdfAsync(sale.Owner, other.Seat(2).TicketId)).StatusCode);
        Assert.Equal(TicketStatusDto.Active, (await GetBookingAsync(sale.Owner, leg.Booking.Pnr)).Seat(2).Status);
        var seat = await QueryAsync(factory, db => db.TripSeats.SingleAsync(s => s.TripId == leg.Trip.TripId && s.SeatNumber == 1, Ct));
        Assert.Equal(TripSeatStatus.Available, seat.Status);
        Assert.Null(seat.BookingId);
        Assert.Equal(rate > 0 ? 1 : 0, await QueryAsync(factory, db => db.Refunds.CountAsync(Ct)));
        await CheckLedgerAsync(factory, rate > 0 ? 1 : 0, kurus / 100m);
    }

    [Fact]
    public async Task Company_cancels_only_its_own_direct_and_connecting_sales_after_first_departure()
    {
        await using var factory = new BusTicketApiFactory();
        var sale = await BuyPairAsync(factory);
        var trip = sale.Purchase.Legs[1].Trip.TripId;
        var direct = await BuyAsync(sale.Other, Request(trip, Success, P(4, GenderDto.Male)));
        factory.Clock.ReadUtc = () => sale.Purchase.Legs[0].Trip.DepartureUtc.AddMinutes(1);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PostCancelTicketAsync(sale.Owner, sale.First.Seat(1).TicketId)).StatusCode);
        var result = await CancelTripAsync(sale.B, trip);
        Assert.Equal((3, 1500m, 1500m, 0, 0), (result.CancelledTicketCount, result.RefundedAmount,
            result.SucceededRefundAmount, result.PendingRefundCount, result.FailedRefundCount));
        foreach (var booking in new[] { await GetBookingAsync(sale.Other, direct.Pnr!), await GetBookingAsync(sale.Owner, sale.Second.Pnr!) })
            Assert.All(booking.Tickets, t => Assert.Equal(new TicketRefundDto(500m, 100, RefundReasonDto.TripCancellation,
                RefundStatusDto.Succeeded), t.Refund));
        Assert.All((await GetBookingAsync(sale.Owner, sale.First.Pnr!)).Tickets, t => Assert.Equal(TicketStatusDto.Active, t.Status));
        Assert.Equal(HttpStatusCode.OK, (await GetPdfAsync(sale.Owner, sale.First.Seat(1).TicketId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await GetPdfAsync(sale.Owner, sale.Second.Seat(1).TicketId)).StatusCode);
        Assert.Empty((await CompanyAuditAsync(sale.A, "&entity=Refund")).Items);
        var audit = (await CompanyAuditAsync(sale.B, "&entity=Refund")).Items;
        Assert.Equal(1500m, audit.Where(a => a.Action == AuditNames.Created)
            .Sum(a => decimal.Parse(a.Change("Amount").NewValue!, CultureInfo.InvariantCulture)));
        Assert.Equal(3, audit.Count(a => a.Action == AuditNames.Updated && a.Change("Status").NewValue == "Succeeded"));
        await CheckLedgerAsync(factory, 2, 1000m);
    }

    [Fact]
    public async Task Foreign_passengers_and_companies_cannot_read_or_cancel_either_leg()
    {
        await using var factory = new BusTicketApiFactory();
        var sale = await BuyPairAsync(factory);
        await CancelTicketAsync(sale.Owner, sale.First.Seat(2).TicketId);
        Assert.Equal(HttpStatusCode.NotFound, (await sale.Other.GetAsync($"/api/connecting-purchases/{sale.Purchase.PurchaseId}", Ct)).StatusCode);
        foreach (var leg in sale.Purchase.Legs)
        {
            var company = leg.Position == 1 ? sale.A : sale.B;
            var foreign = leg.Position == 1 ? sale.B : sale.A;
            Assert.NotNull(leg.Booking);
            Assert.NotNull(leg.Booking.Pnr);
            var id = leg.Booking.Seat(1).TicketId;
            Assert.Equal(HttpStatusCode.NotFound, (await sale.Other.GetAsync($"/api/bookings/{leg.Booking.Pnr}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await GetQuoteAsync(sale.Other, id)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await GetPdfAsync(sale.Other, id)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostCancelTicketAsync(sale.Other, id)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await foreign.GetAsync($"/api/company/trips/{leg.Trip.TripId}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostCancelTripAsync(foreign, leg.Trip.TripId)).StatusCode);
            Assert.Empty(await HistoryAsync(foreign, AuditNames.Ticket, id));
            var ticket = Assert.Single(await HistoryAsync(company, AuditNames.Ticket, id));
            Assert.Equal(leg.Trip.UnitPrice, decimal.Parse(ticket.Change("Price").NewValue!, CultureInfo.InvariantCulture));
            Assert.DoesNotContain(ticket.Changes, c => c.Property == "PassengerName");
        }
        Assert.Empty((await CompanyAuditAsync(sale.B, "&entity=Refund")).Items);
        await CheckLedgerAsync(factory, 1, 270.05m);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Fresh_host_recovers_unknown_or_recorded_outcome_once(bool recorded, bool reject)
    {
        using var database = new TempSqliteDatabase();
        await using (var first = new BusTicketApiFactory(database))
        {
            var sale = await BuyPairAsync(first);
            first.Payments.RejectRefunds = reject;
            if (recorded)
                await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync(
                    "CREATE TRIGGER stop_refund BEFORE UPDATE ON Refunds BEGIN SELECT RAISE(ABORT,'lost response'); END", Ct));
            else
                await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync(
                    "CREATE TRIGGER stop_refund BEFORE INSERT ON SimulatedPurchaseOperations BEGIN SELECT RAISE(ABORT,'unknown'); END", Ct));
            var response = await CancelTripAsync(sale.B, sale.Purchase.Legs[1].Trip.TripId);
            Assert.Equal((1000m, 0m, 2, 0), (response.RefundedAmount, response.SucceededRefundAmount,
                response.PendingRefundCount, response.FailedRefundCount));
            Assert.Equal(2, await QueryAsync(first, db => db.Refunds.CountAsync(r => r.Status == RefundStatus.Pending, Ct)));
            Assert.Equal(recorded ? 3 : 1, await QueryAsync(first, db => db.SimulatedPurchaseOperations.CountAsync(Ct)));
            Assert.Equal(HttpStatusCode.Conflict, (await PostCancelTicketAsync(sale.Owner, sale.Second.Seat(1).TicketId)).StatusCode);
            await QueryAsync(first, db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER stop_refund", Ct));
        }
        await using var next = new BusTicketApiFactory(database);
        await RecoverAsync(next);
        await RecoverAsync(next);
        Assert.Equal(recorded ? 0 : 2, next.Payments.RefundCount);
        await CheckLedgerAsync(next, 2, reject ? 0m : 1000m);
    }

    [Fact]
    public async Task Definitive_rejection_is_neither_completed_nor_pending()
    {
        await using var factory = new BusTicketApiFactory();
        var sale = await BuyPairAsync(factory);
        factory.Payments.RejectRefunds = true;
        var response = await CancelTripAsync(sale.A, sale.Purchase.Legs[0].Trip.TripId);
        Assert.Equal((600.10m, 0m, 0, 2), (response.RefundedAmount, response.SucceededRefundAmount,
            response.PendingRefundCount, response.FailedRefundCount));
        factory.Payments.RejectRefunds = false;
        await RecoverAsync(factory);
        Assert.Equal(2, factory.Payments.RefundCount);
        Assert.All((await GetBookingAsync(sale.Owner, sale.First.Pnr!)).Tickets,
            t => Assert.Equal(RefundStatusDto.Failed, t.Refund?.Status));
        await CheckLedgerAsync(factory, 2, 0m);
    }

    private sealed class PausedGateway(TestPaymentGateway inner) : IPaymentGateway
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken) =>
            inner.ChargeAsync(request, cancellationToken);

        public async Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken cancellationToken)
        {
            if (Entered.TrySetResult())
                await Release.Task.WaitAsync(cancellationToken);
            return await inner.RefundAsync(request, cancellationToken);
        }
    }

    private sealed class PausedFactory : BusTicketApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services => services.AddSingleton<IPaymentGateway, PausedGateway>());
        }
    }

    [Theory]
    [InlineData("company")]
    [InlineData("passenger")]
    [InlineData("parallel")]
    public async Task Cancellation_and_recovery_share_one_effect_per_ticket(string first)
    {
        await using var factory = new PausedFactory();
        var sale = await BuyPairAsync(factory);
        var gate = Assert.IsType<PausedGateway>(factory.Services.GetRequiredService<IPaymentGateway>());
        var trip = sale.Purchase.Legs[1].Trip.TripId;
        var ticket = sale.Second.Seat(1).TicketId;
        var pending = first == "company" ? PostCancelTripAsync(sale.B, trip) : PostCancelTicketAsync(sale.Owner, ticket);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15), Ct);
        try
        {
            if (first == "company")
                Assert.Equal(HttpStatusCode.Conflict, (await PostCancelTicketAsync(sale.Owner, ticket)).StatusCode);
            else if (first == "passenger")
                Assert.Equal(500m, (await CancelTripAsync(sale.B, trip)).SucceededRefundAmount);
            else
                Assert.Equal(450m, (await CancelTicketAsync(sale.Owner, sale.Second.Seat(2).TicketId)).RefundAmount);
            await RecoverAsync(factory);
        }
        finally
        {
            gate.Release.TrySetResult();
        }
        var response = await pending;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (first == "company")
            Assert.Equal(1000m, (await ReadAsync<TripCancellationDto>(response)).SucceededRefundAmount);
        else
            Assert.Equal(RefundStatusDto.Succeeded, (await ReadAsync<TicketCancellationDto>(response)).Refund?.Status);
        Assert.Equal(2, await QueryAsync(factory, db => db.Refunds.CountAsync(Ct)));
        await CheckLedgerAsync(factory, 2, first == "company" ? 1000m : first == "passenger" ? 950m : 900m);
    }

    [Fact]
    public async Task Committed_effect_reserves_allocation_even_when_status_update_was_lost()
    {
        await using var factory = new BusTicketApiFactory();
        var sale = await BuyPairAsync(factory);
        await QueryAsync(factory, db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER stop_finish BEFORE UPDATE ON Refunds BEGIN SELECT RAISE(ABORT,'lost'); END", Ct));
        var result = await CancelTicketAsync(sale.Owner, sale.Second.Seat(1).TicketId);
        Assert.Equal(RefundStatusDto.Pending, result.Refund?.Status);
        await QueryAsync(factory, db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER stop_finish", Ct));
        // Inject an inconsistent prior effect of 600 TRY. Another 450 would fit the charge but exceed this leg.
        await QueryAsync(factory, db => db.Database.ExecuteSqlRawAsync(
            "UPDATE SimulatedPurchaseOperations SET Amount=60000 WHERE Kind='TicketRefund'", Ct));
        var blocked = await CancelTicketAsync(sale.Owner, sale.Second.Seat(2).TicketId);
        Assert.Equal(RefundStatusDto.Pending, blocked.Refund?.Status);
        await RecoverAsync(factory);
        Assert.Equal(2, await QueryAsync(factory, db => db.Refunds.CountAsync(r => r.Status == RefundStatus.Pending, Ct)));
        Assert.Equal(1, await QueryAsync(factory, db => db.SimulatedPurchaseOperations.CountAsync(
            o => o.Kind == PurchaseOperationKind.TicketRefund, Ct)));
    }

    [Fact]
    public async Task Full_cancellation_of_both_trips_exhausts_exactly_one_charge()
    {
        await using var factory = new BusTicketApiFactory();
        var sale = await BuyPairAsync(factory);
        await Task.WhenAll(CancelTripAsync(sale.A, sale.Purchase.Legs[0].Trip.TripId),
            CancelTripAsync(sale.B, sale.Purchase.Legs[1].Trip.TripId));
        await RecoverAsync(factory);
        await CheckLedgerAsync(factory, 4, 1600.10m);
    }
}
