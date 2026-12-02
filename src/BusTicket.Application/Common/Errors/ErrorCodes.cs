namespace BusTicket.Application.Common.Errors;

/// <summary>
/// Stable, machine-readable error codes returned in <c>ProblemDetails.extensions.code</c>.
/// The Blazor client maps these codes to Turkish messages. Feature-specific codes are added
/// in the phase that introduces the feature. Domain rule codes (thrown as <c>DomainException</c>,
/// HTTP 422) are defined next to their rule in the domain, e.g. <c>SeatLayout.ErrorCode</c>.
/// </summary>
public static class ErrorCodes
{
    // General
    public const string ValidationFailed = "validation_failed";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string RateLimited = "rate_limited";
    public const string InternalError = "internal_error";

    // Authentication (phase 1)
    public const string InvalidCredentials = "invalid_credentials";
    public const string InvalidRefreshToken = "invalid_refresh_token";
    public const string EmailAlreadyRegistered = "email_already_registered";
    public const string CurrentPasswordIncorrect = "current_password_incorrect";

    // Companies and fleet (phase 2)
    public const string CompanyNameTaken = "company_name_taken";
    public const string CompanyInactive = "company_inactive";
    public const string BusTypeNameTaken = "bus_type_name_taken";
    public const string BusTypeInUse = "bus_type_in_use";
    public const string PlateNumberTaken = "plate_number_taken";

    // Trips (phase 3)
    public const string BusScheduleConflict = "bus_schedule_conflict";
    public const string BusHasTrips = "bus_has_trips";
    public const string TripHasSales = "trip_has_sales";
    public const string TripDeparted = "trip_departed";
    public const string TripUnavailable = "trip_unavailable";

    // Purchase (phase 4)
    public const string SeatUnavailable = "seat_unavailable";
    public const string SeatNotFound = "seat_not_found";
    public const string GenderRuleViolation = "gender_rule_violation";
    public const string IdempotencyKeyReuse = "idempotency_key_reuse";
    public const string RequestInProgress = "request_in_progress";
    public const string BookingExpired = "booking_expired";
    public const string PaymentDeclined = "payment_declined";
    public const string PaymentInsufficientFunds = "payment_insufficient_funds";
    public const string PaymentGatewayError = "payment_gateway_error";
}
