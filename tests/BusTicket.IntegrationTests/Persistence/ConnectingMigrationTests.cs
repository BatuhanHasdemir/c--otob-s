using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Domain.Bookings;
using BusTicket.Infrastructure.Persistence;
using BusTicket.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.BookingTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TicketTestHelpers;

namespace BusTicket.IntegrationTests.Persistence;

public sealed class ConnectingMigrationTests
{
    [Fact]
    public async Task Upgrade_preserves_direct_sale_refund_relationships_and_filtered_unique_index()
    {
        await using var factory = new BusTicketApiFactory();
        var trip = await CreateBookableTripAsync(factory, price: 500.25m);
        var owner = await PassengerAsync(factory);
        var sale = await BuyAsync(owner.Client, Request(trip.TripId, Success, P(1, GenderDto.Female), P(2, GenderDto.Female)));
        var cancellation = await CancelTicketAsync(owner.Client, sale.Seat(1).TicketId);

        // The current API needs the allocation table. Down drops only connecting tables,
        // leaving the direct sale and its completed refund on the previous schema.
        Refund legacyRefund;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.GetService<IMigrator>().MigrateAsync("20261202203256_AddAuditLogs", Ct);
            Assert.Contains("20261211083026_AddConnectingPurchases", await db.Database.GetPendingMigrationsAsync(Ct));
            legacyRefund = await db.Refunds.AsNoTracking().SingleAsync(Ct);
            Assert.Equal(RefundStatus.Succeeded, legacyRefund.Status);
        }

        await using var upgradedScope = factory.Services.CreateAsyncScope();
        var upgraded = upgradedScope.ServiceProvider.GetRequiredService<AppDbContext>();
        await upgraded.Database.MigrateAsync(Ct);
        Assert.Empty(await upgraded.Database.GetPendingMigrationsAsync(Ct));
        var booking = await upgraded.Bookings.Include(b => b.Tickets).SingleAsync(Ct);
        var payment = await upgraded.Payments.SingleAsync(Ct);
        var refund = await upgraded.Refunds.SingleAsync(Ct);
        Assert.Equal((legacyRefund.Id, legacyRefund.PaymentId), (refund.Id, refund.PaymentId));
        Assert.Equal((sale.BookingId, owner.Auth.User.Id, trip.TripId, sale.Pnr, 1000.50m),
            (booking.Id, booking.UserId, booking.TripId, booking.Pnr, booking.TotalAmount));
        Assert.Equal((booking.Id, 1000.50m), (payment.BookingId, payment.Amount));
        Assert.Equal((payment.Id, (Guid?)sale.Seat(1).TicketId, cancellation.RefundAmount, RefundStatus.Succeeded),
            (refund.PaymentId, refund.TicketId, refund.Amount, refund.Status));
        Assert.Equal(sale.Seat(2).TicketId, Assert.Single(booking.Tickets, t => t.Status == TicketStatus.Active).Id);
        await upgraded.Database.OpenConnectionAsync(Ct);
        await using var command = upgraded.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM pragma_foreign_key_check";
        Assert.Equal(0L, await command.ExecuteScalarAsync(Ct));
        command.CommandText = "SELECT sql FROM sqlite_schema WHERE name = 'UX_Tickets_TripSeatId_Active'";
        var definition = Assert.IsType<string>(await command.ExecuteScalarAsync(Ct));
        Assert.Contains("UNIQUE INDEX", definition);
        Assert.Contains("\"TripSeatId\"", definition);
        Assert.Contains("WHERE \"Status\" = 'Active'", definition);

        var second = await CancelTicketAsync(owner.Client, sale.Seat(2).TicketId);
        Assert.Equal(RefundStatusDto.Succeeded, second.Refund?.Status);
        Assert.Equal(2, factory.Payments.RefundCount);
        Assert.Equal(2, await upgraded.Refunds.CountAsync(r => r.PaymentId == payment.Id && r.Status == RefundStatus.Succeeded, Ct));
        Assert.Empty(await upgraded.SimulatedPurchaseOperations.ToListAsync(Ct));
    }
}
