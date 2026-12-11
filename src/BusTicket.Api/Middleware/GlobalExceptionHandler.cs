using BusTicket.Api.Extensions;
using BusTicket.Application.Common.Errors;
using BusTicket.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BusTicket.Contracts.Common;

namespace BusTicket.Api.Middleware;

/// <summary>
/// Turns every exception into a ProblemDetails response with a stable <c>code</c>.
/// Expected failures (application/domain errors, concurrency conflicts, a busy database) map to
/// 4xx so that business-rule violations and races never surface as 500. Anything else is a bug:
/// it is logged and returned as a generic 500 without internal details.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteConstraintPrimaryKey = 1555;
    private const int SqliteConstraintUnique = 2067;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var error = Classify(exception);

        if (error.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogInformation("Request {Method} {Path} failed with {Status} {Code}",
                httpContext.Request.Method, httpContext.Request.Path, error.Status, error.Code);
        }

        var problem = new ProblemDetails
        {
            Status = error.Status,
            Title = ReasonPhrases.GetReasonPhrase(error.Status),
            Detail = error.Detail,
        };
        problem.Extensions[ProblemDetailsExtensions.CodeExtension] = error.Code;
        foreach (var (key, value) in error.Extensions)
        {
            problem.Extensions[key] = value;
        }

        httpContext.Response.StatusCode = error.Status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ClassifiedError Classify(Exception exception) => exception switch
    {
        AppException app => new(StatusFor(app.Kind), app.Code, app.Message, app.Extensions),
        DomainException domain => new(StatusCodes.Status422UnprocessableEntity, domain.Code, domain.Message, domain.Details),
        DbUpdateConcurrencyException => new(StatusCodes.Status409Conflict, ErrorCodes.ConcurrencyConflict,
            "The resource was modified by another request. Please retry."),
        BadHttpRequestException badRequest => new(badRequest.StatusCode,
            ProblemDetailsExtensions.CodeForStatus(badRequest.StatusCode), badRequest.Message),
        _ when IsDatabaseBusy(exception) => new(StatusCodes.Status409Conflict, ErrorCodes.ConcurrencyConflict,
            "The database is busy. Please retry."),
        _ when IsUniqueViolation(exception) => new(StatusCodes.Status409Conflict, ErrorCodes.ConcurrencyConflict,
            "A concurrent request created the same record. Please retry."),
        _ => new(StatusCodes.Status500InternalServerError, ErrorCodes.InternalError,
            "An unexpected error occurred."),
    };

    private static int StatusFor(ErrorKind kind) => kind switch
    {
        ErrorKind.Validation => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        ErrorKind.PaymentDeclined => StatusCodes.Status402PaymentRequired,
        ErrorKind.ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
        ErrorKind.ExternalServiceFailure => StatusCodes.Status502BadGateway,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>SQLITE_BUSY / SQLITE_LOCKED: lost the single-writer race, safe for the client to retry.</summary>
    private static bool IsDatabaseBusy(Exception exception) =>
        FindSqliteException(exception) is { SqliteErrorCode: SqliteBusy or SqliteLocked };

    /// <summary>
    /// A unique index rejected the insert: services check uniqueness first and answer with a specific
    /// code, so this only happens when two requests race; it is a conflict, never a server error.
    /// </summary>
    private static bool IsUniqueViolation(Exception exception) =>
        exception is DbUpdateException
        && FindSqliteException(exception) is { SqliteExtendedErrorCode: SqliteConstraintUnique or SqliteConstraintPrimaryKey };

    private static SqliteException? FindSqliteException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite)
            {
                return sqlite;
            }
        }

        return null;
    }

    private static readonly IReadOnlyDictionary<string, object?> NoExtensions =
        new Dictionary<string, object?>();

    private sealed record ClassifiedError(
        int Status,
        string Code,
        string Detail,
        IReadOnlyDictionary<string, object?> Extensions)
    {
        public ClassifiedError(int status, string code, string detail)
            : this(status, code, detail, NoExtensions)
        {
        }
    }
}
