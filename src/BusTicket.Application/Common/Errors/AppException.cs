using BusTicket.Contracts.Common;

namespace BusTicket.Application.Common.Errors;

/// <summary>
/// An expected, classified failure of an application use case. Carries a stable error code and
/// optional extra data (e.g. conflicting dates or seat numbers) that the API copies into
/// <c>ProblemDetails.extensions</c>. Messages are English; user-facing text is produced by the client.
/// </summary>
public sealed class AppException : Exception
{
    private static readonly IReadOnlyDictionary<string, object?> NoExtensions =
        new Dictionary<string, object?>();

    public AppException(
        ErrorKind kind,
        string code,
        string message,
        IReadOnlyDictionary<string, object?>? extensions = null)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Kind = kind;
        Code = code;
        Extensions = extensions ?? NoExtensions;
    }

    public ErrorKind Kind { get; }

    public string Code { get; }

    public IReadOnlyDictionary<string, object?> Extensions { get; }

    public static AppException Validation(string message, IReadOnlyDictionary<string, object?>? extensions = null) =>
        new(ErrorKind.Validation, ErrorCodes.ValidationFailed, message, extensions);

    public static AppException NotFound(string message = "The requested resource was not found.") =>
        new(ErrorKind.NotFound, ErrorCodes.NotFound, message);

    public static AppException Forbidden(string message = "You are not allowed to perform this operation.") =>
        new(ErrorKind.Forbidden, ErrorCodes.Forbidden, message);

    public static AppException Conflict(string code, string message, IReadOnlyDictionary<string, object?>? extensions = null) =>
        new(ErrorKind.Conflict, code, message, extensions);

    public static AppException BusinessRule(string code, string message, IReadOnlyDictionary<string, object?>? extensions = null) =>
        new(ErrorKind.BusinessRule, code, message, extensions);
}
