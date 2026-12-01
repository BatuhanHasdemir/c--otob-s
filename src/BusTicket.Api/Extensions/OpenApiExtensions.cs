using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BusTicket.Api.Extensions;

public static class OpenApiExtensions
{
    public const string BearerSchemeName = "Bearer";

    /// <summary>
    /// OpenAPI document with a Bearer (JWT) security scheme, so Swagger UI offers an "Authorize" button
    /// and sends the access token with every request.
    /// </summary>
    public static IServiceCollection AddApiOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[BearerSchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Access token from /api/auth/login (without the 'Bearer ' prefix).",
            };

            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerSchemeName, document)] = [],
            });

            return Task.CompletedTask;
        }));
}
