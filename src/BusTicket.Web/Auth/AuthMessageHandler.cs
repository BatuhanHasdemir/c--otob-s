using System.Net;
using System.Net.Http.Headers;

namespace BusTicket.Web.Auth;

/// <summary>
/// Adds the bearer token to API calls. On a 401 it refreshes the session once (single flight, see
/// <see cref="SessionManager.RefreshAsync"/>) and replays the request once with the new token; if the refresh
/// fails the session is over and the caller sees the 401. Replaying a purchase is safe: the 401 comes from
/// authentication, before the endpoint runs, and the replay carries the same Idempotency-Key.
/// </summary>
public sealed class AuthMessageHandler(SessionManager session) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var accessToken = await session.GetAccessTokenAsync(cancellationToken);
        if (accessToken is null)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        if (request.Content is not null)
        {
            // Buffer the body so the request can be rebuilt for the replay.
            await request.Content.LoadIntoBufferAsync(cancellationToken);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        var refreshed = await session.RefreshAsync(accessToken, cancellationToken);
        if (refreshed is null)
        {
            return response;
        }

        response.Dispose();
        var replay = await CloneAsync(request, cancellationToken);
        replay.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshed);
        return await base.SendAsync(replay, cancellationToken);
    }

    /// <summary>A request message can be sent only once; the replay is a copy (headers, options, body).</summary>
    internal static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage original, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(original.Method, original.RequestUri)
        {
            Version = original.Version,
            VersionPolicy = original.VersionPolicy,
        };

        foreach (var header in original.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        IDictionary<string, object?> options = clone.Options;
        foreach (var option in original.Options)
        {
            options[option.Key] = option.Value;
        }

        if (original.Content is not null)
        {
            var body = await original.Content.ReadAsByteArrayAsync(cancellationToken);
            clone.Content = new ByteArrayContent(body);
            foreach (var header in original.Content.Headers)
            {
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return clone;
    }
}
