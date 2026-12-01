namespace BusTicket.Application.Common.Errors;

/// <summary>
/// Stable, machine-readable error codes returned in <c>ProblemDetails.extensions.code</c>.
/// The Blazor client maps these codes to Turkish messages. Feature-specific codes are added
/// in the phase that introduces the feature.
/// </summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string InternalError = "internal_error";
}
