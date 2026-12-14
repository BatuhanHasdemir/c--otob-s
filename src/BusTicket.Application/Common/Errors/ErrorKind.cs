namespace BusTicket.Application.Common.Errors;

/// <summary>
/// Transport-independent category of an application error.
/// The API layer maps each kind to an HTTP status code; the application layer never deals with HTTP.
/// </summary>
public enum ErrorKind
{
    /// <summary>Input is malformed or out of range (HTTP 400).</summary>
    Validation,

    /// <summary>The caller is not authenticated (HTTP 401).</summary>
    Unauthorized,

    /// <summary>The caller's role does not allow the operation (HTTP 403).</summary>
    Forbidden,

    /// <summary>The resource does not exist or belongs to someone else (HTTP 404).</summary>
    NotFound,

    /// <summary>State or concurrency conflict (HTTP 409).</summary>
    Conflict,

    /// <summary>A business rule was violated (HTTP 422).</summary>
    BusinessRule,

    /// <summary>The payment was declined (HTTP 402).</summary>
    PaymentDeclined,

    /// <summary>An external service such as the payment gateway failed (HTTP 502).</summary>
    ExternalServiceFailure,

    ServiceUnavailable,
}
