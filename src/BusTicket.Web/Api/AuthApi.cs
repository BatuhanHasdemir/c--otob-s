using System.Net;
using System.Net.Http.Json;
using BusTicket.Contracts.Auth;

namespace BusTicket.Web.Api;

/// <summary>The anonymous auth endpoints. Uses a plain HttpClient, never the token-refreshing handler.</summary>
public interface IAuthApi
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <returns>The new session, or null when the server rejected the refresh token (401).</returns>
    Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
}

public sealed class AuthApi(HttpClient http) : IAuthApi
{
    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
        PostAsync("api/auth/login", request, cancellationToken);

    public Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default) =>
        PostAsync("api/auth/register", request, cancellationToken);

    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(
            "api/auth/refresh", new RefreshRequest(refreshToken), ApiJson.Options, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return null;
        }

        await BusTicketApi.EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options, cancellationToken);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync(
            "api/auth/logout", new LogoutRequest(refreshToken), ApiJson.Options, cancellationToken);
        await BusTicketApi.EnsureSuccessAsync(response);
    }

    private async Task<AuthResponse> PostAsync<T>(string url, T body, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(url, body, ApiJson.Options, cancellationToken);
        await BusTicketApi.EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options, cancellationToken))!;
    }
}
