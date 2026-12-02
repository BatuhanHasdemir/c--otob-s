using BusTicket.Domain.Bookings;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Tickets;

/// <summary>
/// The refund schedule from configuration (PLAN.md §5.3: "the rate comes from the RefundPolicy setting,
/// not from code"). Section <c>RefundPolicy</c>, e.g.
/// <c>"Tiers": [ { "HoursBeforeDeparture": 12, "RatePercent": 90 }, { "HoursBeforeDeparture": 2, "RatePercent": 50 } ]</c>.
/// Cancelling with less notice than the shortest tier refunds nothing.
/// </summary>
public sealed class RefundPolicyOptions
{
    public const string SectionName = "RefundPolicy";

    public List<RefundTierOptions> Tiers { get; set; } = [];

    public RefundPolicy ToPolicy() =>
        new(Tiers.Select(t => new RefundTier(TimeSpan.FromHours(t.HoursBeforeDeparture), t.RatePercent)));
}

public sealed class RefundTierOptions
{
    public double HoursBeforeDeparture { get; set; }

    public int RatePercent { get; set; }
}

/// <summary>Checked at startup: a broken schedule stops the API instead of refunding the wrong amount.</summary>
public sealed class RefundPolicyOptionsValidator : IValidateOptions<RefundPolicyOptions>
{
    public ValidateOptionsResult Validate(string? name, RefundPolicyOptions options)
    {
        if (options.Tiers.Count == 0)
        {
            return ValidateOptionsResult.Fail("RefundPolicy:Tiers must contain at least one tier.");
        }

        if (options.Tiers.Any(t => !double.IsFinite(t.HoursBeforeDeparture) || t.HoursBeforeDeparture > 24 * 365))
        {
            return ValidateOptionsResult.Fail("RefundPolicy:Tiers:HoursBeforeDeparture must be a number of hours up to a year.");
        }

        try
        {
            options.ToPolicy();
            return ValidateOptionsResult.Success;
        }
        catch (ArgumentException exception)
        {
            return ValidateOptionsResult.Fail($"RefundPolicy is invalid: {exception.Message}");
        }
    }
}
