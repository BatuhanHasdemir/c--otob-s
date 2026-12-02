using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BusTicket.Application.Abstractions;
using BusTicket.Domain.Bookings;
using BusTicket.Domain.Common;

namespace BusTicket.Application.Bookings;

public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>PLAN.md §6 step 4: the charge call is abandoned (and counted as failed) after this time.</summary>
    [Range(1, 110)]
    public int TimeoutSeconds { get; set; } = 30;

    public TimeSpan Timeout => TimeSpan.FromSeconds(TimeoutSeconds);
}

public sealed class BookingSweeperOptions
{
    public const string SectionName = "BookingSweeper";

    public bool Enabled { get; set; } = true;

    [Range(1, 3600)]
    public int IntervalSeconds { get; set; } = 30;

    /// <summary>PendingPayment bookings older than this are expired. Must exceed the payment timeout.</summary>
    [Range(1, 86_400)]
    public int PendingTimeoutSeconds { get; set; } = 120;

    public TimeSpan Interval => TimeSpan.FromSeconds(IntervalSeconds);

    public TimeSpan PendingTimeout => TimeSpan.FromSeconds(PendingTimeoutSeconds);
}

/// <summary>PLAN.md §6.3: uniformly random characters from the PNR alphabet, using a CSPRNG.</summary>
public sealed class RandomPnrGenerator : IPnrGenerator
{
    public string Generate() => RandomNumberGenerator.GetString(BookingReference.Alphabet, BookingReference.Length);
}

/// <summary>
/// Fingerprint of a purchase request for idempotency (PLAN.md §6.2): trip and passengers (seat, gender,
/// cleaned name), independent of passenger order. The payment token is deliberately left out so nothing
/// derived from it is ever stored.
/// </summary>
public static class BookingRequestHash
{
    public static string Compute(Guid tripId, IEnumerable<(int SeatNumber, Gender Gender, string FullName)> passengers)
    {
        var canonical = new StringBuilder(tripId.ToString("N", CultureInfo.InvariantCulture));
        foreach (var passenger in passengers.OrderBy(p => p.SeatNumber))
        {
            canonical.Append('|')
                .Append(passenger.SeatNumber.ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(passenger.Gender.ToString())
                .Append(':')
                .Append(TextNormalizer.CleanName(passenger.FullName));
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }
}
