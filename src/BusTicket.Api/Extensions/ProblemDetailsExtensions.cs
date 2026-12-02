using BusTicket.Api.Middleware;
using BusTicket.Application.Common.Errors;
using BusTicket.Contracts.Common;

namespace BusTicket.Api.Extensions;

public static class ProblemDetailsExtensions
{
    public const string CodeExtension = "code";

    /// <summary>
    /// Every error response is RFC 9457 ProblemDetails with a stable <c>code</c> extension:
    /// exceptions go through <see cref="GlobalExceptionHandler"/>; framework-generated errors
    /// (model validation 400, unknown route 404, 401/403 from auth) get a code from their status.
    /// </summary>
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var extensions = context.ProblemDetails.Extensions;
            if (!extensions.ContainsKey(CodeExtension))
            {
                var status = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
                extensions[CodeExtension] = CodeForStatus(status);
            }
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        return services;
    }

    public static string CodeForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => ErrorCodes.ValidationFailed,
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthorized,
        StatusCodes.Status403Forbidden => ErrorCodes.Forbidden,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status409Conflict => ErrorCodes.ConcurrencyConflict,
        StatusCodes.Status429TooManyRequests => ErrorCodes.RateLimited,
        >= 500 => ErrorCodes.InternalError,
        _ => $"http_{statusCode}",
    };
}
