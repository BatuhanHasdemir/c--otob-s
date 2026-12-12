using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Persistence.Conventions;

/// <summary>
/// Model-wide storage conventions, applied once so no entity configuration can forget them:
/// <list type="bullet">
/// <item>Every <see cref="DateTime"/> is stored as UTC and read back with <see cref="DateTimeKind.Utc"/>.</item>
/// <item>Every <see cref="decimal"/> is money (TRY) and stored as whole kuruş in an INTEGER column,
/// because SQLite cannot ORDER BY / SUM over EF Core's TEXT representation of decimal.</item>
/// <item>Domain enums are stored by name, so the database stays readable and reordering enum
/// members can never silently change the meaning of stored rows.</item>
/// </list>
/// </summary>
public static class PersistenceConventions
{
    private const int EnumMaxLength = 32;

    public static void Apply(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<decimal>().HaveConversion<KurusConverter>();

        StoreByName<ConnectingPurchaseState>(configurationBuilder);
        StoreByName<PurchaseOperationKind>(configurationBuilder);
        StoreByName<Gender>(configurationBuilder);
        StoreByName<TripStatus>(configurationBuilder);
        StoreByName<TripSeatStatus>(configurationBuilder);
        StoreByName<BookingStatus>(configurationBuilder);
        StoreByName<TicketStatus>(configurationBuilder);
        StoreByName<PaymentStatus>(configurationBuilder);
        StoreByName<RefundStatus>(configurationBuilder);
        StoreByName<RefundReason>(configurationBuilder);
    }

    private static void StoreByName<TEnum>(ModelConfigurationBuilder configurationBuilder)
        where TEnum : struct, Enum =>
        configurationBuilder.Properties<TEnum>().HaveConversion<string>().HaveMaxLength(EnumMaxLength);
}
