using System.Buffers.Text;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;

namespace BusTicket.Web.Auth;

/// <summary>Claim names in the API's access token (PLAN.md §7) and the roles it issues.</summary>
public static class JwtClaims
{
    public const string AuthenticationType = "jwt";
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
    public const string CompanyId = "company_id";

    public const string PassengerRole = "Passenger";
    public const string CompanyAdminRole = "CompanyAdmin";
    public const string PlatformAdminRole = "PlatformAdmin";

    /// <summary>
    /// Reads the claims of a JWT without checking its signature. That is fine here: the client uses them only to
    /// shape the UI, and the API validates the token on every request.
    /// </summary>
    /// <returns>The principal, or null when the token is malformed.</returns>
    public static ClaimsPrincipal? TryRead(string accessToken)
    {
        var parts = accessToken.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
            if (payload.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var claims = new List<Claim>();
            foreach (var property in payload.RootElement.EnumerateObject())
            {
                switch (property.Value.ValueKind)
                {
                    case JsonValueKind.String:
                        claims.Add(new Claim(property.Name, property.Value.GetString()!));
                        break;
                    case JsonValueKind.Array:
                        claims.AddRange(property.Value.EnumerateArray()
                            .Where(item => item.ValueKind == JsonValueKind.String)
                            .Select(item => new Claim(property.Name, item.GetString()!)));
                        break;
                    case JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False:
                        claims.Add(new Claim(property.Name, property.Value.GetRawText()));
                        break;
                }
            }

            return new ClaimsPrincipal(new ClaimsIdentity(claims, AuthenticationType, Name, Role));
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }
}

/// <summary>Turns the <see cref="SessionManager"/> session into Blazor's authentication state (UX only).</summary>
public sealed class JwtAuthenticationStateProvider : AuthenticationStateProvider, IDisposable
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    private readonly SessionManager _session;

    public JwtAuthenticationStateProvider(SessionManager session)
    {
        _session = session;
        _session.Changed += OnSessionChanged;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        await _session.EnsureRestoredAsync();
        return Build(_session.Current);
    }

    public void Dispose() => _session.Changed -= OnSessionChanged;

    private void OnSessionChanged() => NotifyAuthenticationStateChanged(Task.FromResult(Build(_session.Current)));

    private static AuthenticationState Build(UserSession? session) =>
        session is not null && JwtClaims.TryRead(session.AccessToken) is { } principal
            ? new AuthenticationState(principal)
            : Anonymous;
}
