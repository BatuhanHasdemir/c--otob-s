namespace BusTicket.Application.Abstractions;

/// <summary>
/// Source of the current time. Always returns UTC (<see cref="DateTimeKind.Utc"/>).
/// Abstracted so tests can control time (refund thresholds, sweeper age, departure checks).
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
