namespace BusTicket.Contracts.Common;

/// <summary>
/// Input limits of the HTTP contract, shared by the request records' validation attributes and the
/// Blazor forms, so both sides reject the same input.
/// </summary>
public static class ContractLimits
{
    public const int EmailMaxLength = 256;
    public const int PasswordMinLength = 10;
    public const int PasswordMaxLength = 128;
    public const int PersonNameMinLength = 2;
    public const int PersonNameMaxLength = 100;
    public const int RefreshTokenMaxLength = 128;

    public const int MaxPassengersPerBooking = 5;
    public const int PaymentTokenMaxLength = 64;
    public const int IdempotencyKeyMinLength = 8;
    public const int IdempotencyKeyMaxLength = 100;

    public const int TripSearchMaxPageSize = 50;

    /// <summary>Days covered by <c>GET /api/trips/dates</c> when the caller does not say.</summary>
    public const int TripDatesDefaultDays = 30;

    public const int TripDatesMaxDays = 60;

    /// <summary>
    /// The week of <c>GET /api/trips/routes</c> and <c>GET /api/trips/offers</c>: today in Turkey and the six days
    /// after it.
    /// </summary>
    public const int TripWeekDays = 7;

    public const int AuditLogMaxPageSize = 100;
}
