using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BusTicket.Infrastructure.Persistence.Conventions;

/// <summary>
/// Converts a TRY amount (<see cref="decimal"/>) to whole kuruş (<see cref="long"/>) and back.
/// Amounts with fractions of a kuruş are rejected: rounding is a business decision
/// (e.g. refund rounding) and belongs to the domain, not to the storage layer.
/// </summary>
public sealed class KurusConverter()
    : ValueConverter<decimal, long>(
        value => ToKurus(value),
        value => FromKurus(value))
{
    public static long ToKurus(decimal amount)
    {
        var kurus = amount * 100m;
        if (kurus != decimal.Truncate(kurus))
        {
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"Amount {amount} has a fraction of a kuruş; round it in the domain before saving."));
        }

        return decimal.ToInt64(kurus);
    }

    public static decimal FromKurus(long kurus) => kurus / 100m;
}
