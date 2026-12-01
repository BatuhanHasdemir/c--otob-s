using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BusTicket.Infrastructure.Persistence.Conventions;

/// <summary>
/// Stores only UTC <see cref="DateTime"/> values and marks values read from SQLite as UTC.
/// A non-UTC value is a programming error (all times must come from <c>IClock</c> or be converted
/// from Europe/Istanbul explicitly), so it fails loudly instead of being silently shifted.
/// </summary>
public sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, DateTime>(
        value => EnsureUtc(value),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
{
    public static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : throw new InvalidOperationException(
                $"Only UTC DateTime values can be persisted (got Kind={value.Kind}).");
}
