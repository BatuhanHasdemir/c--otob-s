using System.Net;
using System.Text.Json;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Web.Api;

namespace BusTicket.Web.Purchase;

/// <summary>
/// Chooses the Idempotency-Key of a purchase (PLAN.md §6.2). When the outcome of an attempt is unknown (network
/// error, timeout, 5xx, still in progress) the same request is retried with the same key, so the server returns
/// the first outcome instead of buying twice. After a definite answer, or when the request changes, the next
/// purchase is a new attempt with a new key (the server replays a failed booking's error for its key).
/// </summary>
public sealed class PurchaseAttempt
{
    private string? _key;
    private string? _fingerprint;

    public string KeyFor(CreateBookingRequest request)
    {
        var fingerprint = JsonSerializer.Serialize(request, ApiJson.Options);
        if (_key is null || !string.Equals(fingerprint, _fingerprint, StringComparison.Ordinal))
        {
            _key = Guid.NewGuid().ToString("N");
            _fingerprint = fingerprint;
        }

        return _key;
    }

    /// <summary>Forgets the key when <paramref name="failure"/> (or a success, when null) is a definite answer.</summary>
    public void Complete(Exception? failure = null)
    {
        if (failure is null || IsDefinite(failure))
        {
            _key = null;
            _fingerprint = null;
        }
    }

    public static bool IsDefinite(Exception failure) =>
        failure is ApiException api
        && !(api.Status == HttpStatusCode.Conflict && api.Code == ErrorCodes.RequestInProgress)
        && ((int)api.Status < 500 || api.Status == HttpStatusCode.BadGateway);
}

/// <summary>A payment simulator token (PLAN.md §6.3): the client never sees or sends card numbers.</summary>
public sealed record TestCard(string Token, string Label, string Description);

public static class TestCards
{
    public static IReadOnlyList<TestCard> All { get; } =
    [
        new("tok_success", "Başarılı ödeme", "Ödeme onaylanır ve bilet kesilir."),
        new("tok_declined", "Reddedilen kart", "Banka ödemeyi reddeder; koltuklar serbest kalır."),
        new("tok_insufficient_funds", "Yetersiz bakiye", "Kart bakiyesi yetmez; koltuklar serbest kalır."),
        new("tok_gateway_error", "Ödeme servisi hatası", "Ödeme servisi hata verir; koltuklar serbest kalır."),
    ];
}
