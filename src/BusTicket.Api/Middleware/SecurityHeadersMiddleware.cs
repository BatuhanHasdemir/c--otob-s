namespace BusTicket.Api.Middleware;

/// <summary>
/// Security headers for API responses (PLAN.md §10). The API only returns JSON, so its CSP allows
/// nothing. Swagger UI (development only) needs its own scripts and styles and is excluded from the CSP.
/// The Blazor client's CSP is defined with the client (phase 5).
/// </summary>
/// <remarks>
/// Headers are added in <c>OnStarting</c>, right before the response is sent: the exception handler
/// clears all headers when it turns an exception into ProblemDetails, so headers set earlier would be
/// lost on exactly the error responses.
/// </remarks>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            Apply((HttpContext)state);
            return Task.CompletedTask;
        }, context);

        return next(context);
    }

    private static void Apply(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";

        if (!context.Request.Path.StartsWithSegments("/swagger"))
        {
            headers.ContentSecurityPolicy = ApiContentSecurityPolicy;
        }
    }
}
