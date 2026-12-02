using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace BusTicket.Api.Extensions;

public static class CorsExtensions
{
    public const string WebClientPolicy = "WebClient";
    public const string AllowedOriginsKey = "Cors:AllowedOrigins";

    /// <summary>
    /// Allows cross-origin calls only from the Blazor client's origin(s) listed in
    /// <c>Cors:AllowedOrigins</c>. An empty list allows no cross-origin caller.
    /// </summary>
    public static IServiceCollection AddWebClientCors(this IServiceCollection services)
    {
        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IConfiguration>((options, configuration) =>
            {
                var origins = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];
                options.AddPolicy(WebClientPolicy, policy => policy
                    .WithOrigins(origins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    // The ticket PDF's file name: not readable by a cross-origin caller unless exposed.
                    .WithExposedHeaders(HeaderNames.ContentDisposition));
            });

        return services;
    }
}
