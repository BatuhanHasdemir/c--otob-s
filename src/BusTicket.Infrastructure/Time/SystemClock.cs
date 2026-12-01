using BusTicket.Application.Abstractions;

namespace BusTicket.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
