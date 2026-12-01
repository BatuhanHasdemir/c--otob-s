using Microsoft.EntityFrameworkCore;

namespace BusTicket.Infrastructure.Persistence.Conventions;

/// <summary>
/// Model-wide storage conventions, applied once so no entity configuration can forget them:
/// <list type="bullet">
/// <item>Every <see cref="DateTime"/> is stored as UTC and read back with <see cref="DateTimeKind.Utc"/>.</item>
/// <item>Every <see cref="decimal"/> is money (TRY) and stored as whole kuruş in an INTEGER column,
/// because SQLite cannot ORDER BY / SUM over EF Core's TEXT representation of decimal.</item>
/// </list>
/// </summary>
public static class PersistenceConventions
{
    public static void Apply(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<decimal>().HaveConversion<KurusConverter>();
    }
}
