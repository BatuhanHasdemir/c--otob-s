using BusTicket.Application.Abstractions;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>Real time plus an adjustable offset, so tests can jump forward (e.g. past token expiry).</summary>
public sealed class TestClock : IClock
{
    private long _offsetTicks;

    internal Func<DateTime>? ReadUtc { get; set; }

    public DateTime UtcNow => ReadUtc?.Invoke() ?? DateTime.UtcNow.AddTicks(Interlocked.Read(ref _offsetTicks));

    public void Advance(TimeSpan by) => Interlocked.Add(ref _offsetTicks, by.Ticks);

    public void Reset()
    {
        ReadUtc = null;
        Interlocked.Exchange(ref _offsetTicks, 0);
    }
}
