namespace BusTicket.Application.Auth;

public static class Roles
{
    public const string Passenger = "Passenger";
    public const string CompanyAdmin = "CompanyAdmin";
    public const string PlatformAdmin = "PlatformAdmin";

    public static IReadOnlyList<string> All { get; } = [Passenger, CompanyAdmin, PlatformAdmin];
}
