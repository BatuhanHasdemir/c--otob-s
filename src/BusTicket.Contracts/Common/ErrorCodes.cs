namespace BusTicket.Contracts.Common;

/// <summary>
/// Stable, machine-readable error codes returned in <c>ProblemDetails.extensions.code</c>, part of the
/// HTTP contract. The Blazor client maps every code to a Turkish message (a test checks it covers them all).
/// Feature-specific codes are added in the phase that introduces the feature.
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

    // Cancellation and refunds (phase 6)
    public const string TicketNotActive = "ticket_not_active";
    public const string TripAlreadyCancelled = "trip_already_cancelled";

    // Domain rules (HTTP 422). The domain defines them next to each rule; they are repeated here so clients
    // know them (a unit test keeps the ones the domain exposes as constants in sync).
    public const string InvalidSeatLayout = "invalid_seat_layout";
    public const string InvalidPlateNumber = "invalid_plate_number";
    public const string InvalidCompanyName = "invalid_company_name";
    public const string InvalidBusTypeName = "invalid_bus_type_name";
    public const string BusInactive = "bus_inactive";
    public const string SameOriginAndDestination = "same_origin_and_destination";
    public const string InvalidPrice = "invalid_price";
    public const string InvalidListPrice = "invalid_list_price";
    public const string InvalidDuration = "invalid_duration";
    public const string InvalidDateRange = "invalid_date_range";
    public const string DateRangeTooLong = "date_range_too_long";
    public const string NoDaysSelected = "no_days_selected";
    public const string NoTripsInRange = "no_trips_in_range";
    public const string TooManyTrips = "too_many_trips";
    public const string DepartureInPast = "departure_in_past";
    public const string InvalidLocalTime = "invalid_local_time";
    public const string InvalidPassengerName = "invalid_passenger_name";
}
