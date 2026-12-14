using System.Net.Http.Json;
using System.Text.Json;
using BusTicket.Contracts.Bookings;

namespace BusTicket.Web.Api;

public sealed partial class BusTicketApi
{
    private const string Purchases = "api/connecting-purchases";

    public Task<List<ConnectingPurchaseSummary>> GetConnectingPurchasesAsync(CancellationToken ct = default) =>
        GetAsync<List<ConnectingPurchaseSummary>>(Purchases, ct);

    public Task<ConnectingPurchaseDto> GetConnectingPurchaseAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<ConnectingPurchaseDto>($"{Purchases}/{id}", ct);

    public Task<ConnectingPurchaseDto> GetConnectingPurchaseByKeyAsync(string key, CancellationToken ct = default) =>
        SendPurchaseAsync(key, null, ct);

    public Task<ConnectingPurchaseDto> PurchaseConnectionAsync(CreateConnectingPurchaseRequest body,
        string key, CancellationToken ct = default) => SendPurchaseAsync(key, body, ct);

    private async Task<ConnectingPurchaseDto> SendPurchaseAsync(string key, CreateConnectingPurchaseRequest? body,
        CancellationToken ct)
    {
        using var message = body is null
            ? new HttpRequestMessage(HttpMethod.Get, $"{Purchases}/by-key")
            : new HttpRequestMessage(HttpMethod.Post, Purchases) { Content = JsonContent.Create(body, options: ApiJson.Options) };
        message.Headers.Add(IdempotencyKeyHeader, key);
        using var response = await http.SendAsync(message, ct);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<ConnectingPurchaseDto>(ApiJson.Options, ct)
            ?? throw new JsonException();
    }
}
