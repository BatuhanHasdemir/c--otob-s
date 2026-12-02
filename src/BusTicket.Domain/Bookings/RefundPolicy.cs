namespace BusTicket.Domain.Bookings;

/// <summary>One step of the refund schedule: cancelling at least this long before departure refunds this rate.</summary>
public sealed record RefundTier(TimeSpan MinTimeBeforeDeparture, int RatePercent);

/// <summary>
/// How much of a ticket's price a passenger gets back when cancelling (PLAN.md §5.3). The tiers come from
/// configuration; the default is ≥ 12 h → 90 %, 2–12 h → 50 %, under 2 h → 0 % (cancelled without refund).
/// A tier applies when the time left is at least its threshold, so the boundaries belong to the higher rate.
/// </summary>
public sealed class RefundPolicy
{
    private readonly IReadOnlyList<RefundTier> _tiers;

    public RefundPolicy(IEnumerable<RefundTier> tiers)
    {
        ArgumentNullException.ThrowIfNull(tiers);
        _tiers = tiers.OrderByDescending(t => t.MinTimeBeforeDeparture).ToList();

        foreach (var tier in _tiers)
        {
            if (tier.MinTimeBeforeDeparture <= TimeSpan.Zero)
            {
                throw new ArgumentException("Every refund tier needs a positive time before departure.", nameof(tiers));
            }

            if (tier.RatePercent is < 0 or > 100)
            {
                throw new ArgumentException("Refund rates must be between 0 and 100 percent.", nameof(tiers));
            }
        }

        for (var i = 1; i < _tiers.Count; i++)
        {
            if (_tiers[i].MinTimeBeforeDeparture == _tiers[i - 1].MinTimeBeforeDeparture)
            {
                throw new ArgumentException("Two refund tiers have the same threshold.", nameof(tiers));
            }

            // Cancelling earlier must never refund less than cancelling later.
            if (_tiers[i].RatePercent > _tiers[i - 1].RatePercent)
            {
                throw new ArgumentException("A shorter notice cannot refund more than a longer one.", nameof(tiers));
            }
        }
    }

    public static RefundPolicy Default { get; } = new(
    [
        new RefundTier(TimeSpan.FromHours(12), 90),
        new RefundTier(TimeSpan.FromHours(2), 50),
    ]);

    /// <summary>Tiers ordered from the longest notice to the shortest.</summary>
    public IReadOnlyList<RefundTier> Tiers => _tiers;

    /// <summary>The refund rate for cancelling at <paramref name="nowUtc"/>; 0 when no tier applies.</summary>
    public int RateFor(DateTime departureUtc, DateTime nowUtc)
    {
        var timeLeft = departureUtc - nowUtc;
        return _tiers.FirstOrDefault(t => timeLeft >= t.MinTimeBeforeDeparture)?.RatePercent ?? 0;
    }

    /// <summary>The refunded amount in TRY, rounded to whole kuruş with halves rounded away from zero.</summary>
    public static decimal Amount(decimal price, int ratePercent)
    {
        if (price < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");
        }

        if (ratePercent is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(ratePercent), "Rate must be between 0 and 100.");
        }

        return decimal.Round(price * ratePercent / 100m, 2, MidpointRounding.AwayFromZero);
    }
}
