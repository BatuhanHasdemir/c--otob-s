using System.ComponentModel.DataAnnotations;

namespace BusTicket.Application.Auth;

public sealed class RefreshTokenOptions
{
    public const string SectionName = "RefreshTokens";

    [Range(1, 90)]
    public int LifetimeDays { get; set; } = 14;

    public TimeSpan Lifetime => TimeSpan.FromDays(LifetimeDays);
}
