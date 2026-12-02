using System.Collections.Concurrent;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Infrastructure.Payments;
using Microsoft.Extensions.Options;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>
/// The real payment simulator (no delay) plus a hook that runs while a charge is "in flight", so tests
/// can make things happen between the claim and the confirmation (sweeper, clock, trip changes).
/// </summary>
public sealed class TestPaymentGateway : IPaymentGateway
{
    private readonly FakePaymentGateway _inner =
        new(Options.Create(new FakePaymentGatewayOptions { SimulatedDelayMilliseconds = 0 }));

    private Func<ChargeRequest, Task>? _duringNextCharge;
    private int _charges;
    private int _refunds;

    public int ChargeCount => Volatile.Read(ref _charges);

    public int RefundCount => Volatile.Read(ref _refunds);

    /// <summary>Runs once, inside the next charge call, before the simulator answers.</summary>
    public void DuringNextCharge(Func<ChargeRequest, Task> action) => Volatile.Write(ref _duringNextCharge, action);

    public async Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _charges);
        var hook = Interlocked.Exchange(ref _duringNextCharge, null);
        if (hook is not null)
        {
            await hook(request);
        }

        return await _inner.ChargeAsync(request, cancellationToken);
    }

    /// <summary>While true, every refund is rejected by the "provider".</summary>
    public bool RejectRefunds { get; set; }

    public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _refunds);
        return RejectRefunds
            ? Task.FromResult(new RefundResult(false, null))
            : _inner.RefundAsync(request, cancellationToken);
    }
}

/// <summary>Random PNRs, unless a test queued specific ones (to force a collision).</summary>
public sealed class TestPnrGenerator : IPnrGenerator
{
    private readonly RandomPnrGenerator _random = new();
    private readonly ConcurrentQueue<string> _queued = new();

    public void Enqueue(params string[] pnrs)
    {
        foreach (var pnr in pnrs)
        {
            _queued.Enqueue(pnr);
        }
    }

    public string Generate() => _queued.TryDequeue(out var pnr) ? pnr : _random.Generate();
}
