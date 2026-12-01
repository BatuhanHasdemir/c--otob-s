using System.Text.Json.Serialization;

namespace BusTicket.Api.Extensions;

public static class JsonExtensions
{
    /// <summary>
    /// Controllers with enums written and read as names ("Scheduled", "Female", "Monday") instead of
    /// numbers. The same setting is applied to the minimal-API JSON options used by ProblemDetails and OpenAPI.
    /// </summary>
    public static IServiceCollection AddApiJson(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return services;
    }
}
