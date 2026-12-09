using BusTicket.Contracts.Bookings;
using Microsoft.Extensions.Options;

namespace BusTicket.Application.Tickets;

/// <summary>
/// The refund schedule for anyone to read (phase 15): the home page's questions answer "what do I get back" with the
/// configured tiers instead of a copy of them in the client.
/// </summary>
public interface IRefundPolicyService
{
    RefundPolicyDto Get();
}

public sealed class RefundPolicyService(IOptions<RefundPolicyOptions> options) : IRefundPolicyService
{
    public RefundPolicyDto Get() =>
        new(options.Value.ToPolicy().Tiers
            .Select(t => new RefundTierDto(t.MinTimeBeforeDeparture.TotalHours, t.RatePercent))
            .ToList());
}
