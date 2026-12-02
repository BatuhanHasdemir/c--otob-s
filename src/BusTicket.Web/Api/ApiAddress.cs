using Microsoft.Extensions.Configuration;

namespace BusTicket.Web.Api;

/// <summary>Where the API lives, from <c>wwwroot/appsettings*.json</c>.</summary>
public static class ApiAddress
{
    /// <summary>
    /// <c>Api:BaseUrl</c>, except on a plain-http page in development where <c>Api:HttpBaseUrl</c> (when set) is
    /// used, so the client also runs without a trusted development certificate. Always ends with '/'.
    /// </summary>
    public static Uri Resolve(IConfiguration configuration, string pageBaseAddress)
    {
        var pageIsHttp = Uri.TryCreate(pageBaseAddress, UriKind.Absolute, out var page) && page.Scheme == Uri.UriSchemeHttp;
        var httpBaseUrl = configuration["Api:HttpBaseUrl"];
        var configured = pageIsHttp && !string.IsNullOrWhiteSpace(httpBaseUrl) ? httpBaseUrl : configuration["Api:BaseUrl"];

        if (string.IsNullOrWhiteSpace(configured) || !Uri.TryCreate(configured, UriKind.Absolute, out var api)
            || (api.Scheme != Uri.UriSchemeHttps && api.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("Api:BaseUrl must be an absolute http(s) URL in wwwroot/appsettings.json.");
        }

        return api.AbsoluteUri.EndsWith('/') ? api : new Uri(api.AbsoluteUri + "/");
    }
}
