using System.Globalization;
using System.Net.Http.Json;
using BusTicket.Contracts.Auth;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Api;

/// <summary>
/// Typed access to the API. The HttpClient runs through <see cref="Auth.AuthMessageHandler"/>, which adds the
/// access token and transparently refreshes it once on a 401. Failures surface as <see cref="ApiException"/>.
/// </summary>
public sealed partial class BusTicketApi(HttpClient http)
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    public Task<List<CityDto>> GetCitiesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<CityDto>>("api/cities", cancellationToken);

    public Task<PagedResult<TripSummaryDto>> SearchTripsAsync(
        int originCityId, int destinationCityId, DateOnly date, int page, int size, CancellationToken cancellationToken = default) =>
        GetAsync<PagedResult<TripSummaryDto>>(
            string.Create(
                CultureInfo.InvariantCulture,
                $"api/trips?originCityId={originCityId}&destinationCityId={destinationCityId}&date={date:yyyy-MM-dd}&page={page}&size={size}"),
            cancellationToken);

    /// <summary>
    /// The day's direct trips on the route or, when it has none that day, its connecting journeys (phase 20): only the
    /// list the answer's kind names is filled and paged.
    /// </summary>
    public Task<JourneySearchResultDto> SearchJourneysAsync(
        int originCityId, int destinationCityId, DateOnly date, int page, int size, CancellationToken cancellationToken = default) =>
        GetAsync<JourneySearchResultDto>(
            string.Create(
                CultureInfo.InvariantCulture,
                $"api/journeys?originCityId={originCityId}&destinationCityId={destinationCityId}&date={date:yyyy-MM-dd}&page={page}&size={size}"),
            cancellationToken);

    /// <summary>
    /// The days with something on sale on the route, <paramref name="days"/> Turkey days from <paramref name="from"/>,
    /// earliest first: days with direct trips, and days without one that have connecting journeys (phase 20).
    /// </summary>
    public Task<List<TripDateDto>> GetTripDatesAsync(
        int originCityId, int destinationCityId, DateOnly from, int days, CancellationToken cancellationToken = default) =>
        GetAsync<List<TripDateDto>>(
            string.Create(
                CultureInfo.InvariantCulture,
                $"api/trips/dates?originCityId={originCityId}&destinationCityId={destinationCityId}&from={from:yyyy-MM-dd}&days={days}"),
            cancellationToken);

    /// <summary>
    /// Every origin with bookable trips, where they go (any future day) and where they lead with one transfer: the routes
    /// the search can find.
    /// </summary>
    public Task<List<RouteConnectionDto>> GetRouteConnectionsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<RouteConnectionDto>>("api/trips/connections", cancellationToken);

    /// <summary>This week's destinations of the origin (today in Turkey and six more days), cheapest first.</summary>
    public Task<TripWeekDto<RouteOfferDto>> GetWeekRoutesAsync(int originCityId, CancellationToken cancellationToken = default) =>
        GetAsync<TripWeekDto<RouteOfferDto>>(
            string.Create(CultureInfo.InvariantCulture, $"api/trips/routes?originCityId={originCityId}"),
            cancellationToken);

    /// <summary>This week's price list of the route: one row per company, cheapest first.</summary>
    public Task<TripWeekDto<CompanyOfferDto>> GetWeekOffersAsync(
        int originCityId, int destinationCityId, CancellationToken cancellationToken = default) =>
        GetAsync<TripWeekDto<CompanyOfferDto>>(
            string.Create(
                CultureInfo.InvariantCulture,
                $"api/trips/offers?originCityId={originCityId}&destinationCityId={destinationCityId}"),
            cancellationToken);

    /// <summary>What is on sale, summed up for the home page's sections below the search (phase 15).</summary>
    public Task<TripHighlightsDto> GetTripHighlightsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<TripHighlightsDto>("api/trips/highlights", cancellationToken);

    /// <summary>The configured refund schedule, longest notice first (public).</summary>
    public Task<RefundPolicyDto> GetRefundPolicyAsync(CancellationToken cancellationToken = default) =>
        GetAsync<RefundPolicyDto>("api/refund-policy", cancellationToken);

    public Task<SeatMapDto> GetSeatMapAsync(Guid tripId, CancellationToken cancellationToken = default) =>
        GetAsync<SeatMapDto>($"api/trips/{tripId}/seats", cancellationToken);

    /// <param name="idempotencyKey">One key per purchase attempt; a retry of the same attempt reuses it.</param>
    public async Task<BookingDto> PurchaseAsync(
        CreateBookingRequest request, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "api/bookings")
        {
            Content = JsonContent.Create(request, options: ApiJson.Options),
        };
        message.Headers.Add(IdempotencyKeyHeader, idempotencyKey);
        using var response = await http.SendAsync(message, cancellationToken);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<BookingDto>(ApiJson.Options, cancellationToken))!;
    }

    public Task<List<BookingDto>> GetMyBookingsAsync(CancellationToken cancellationToken = default) =>
        GetAsync<List<BookingDto>>("api/bookings", cancellationToken);

    public Task<BookingDto> GetBookingAsync(string pnr, CancellationToken cancellationToken = default) =>
        GetAsync<BookingDto>($"api/bookings/{Uri.EscapeDataString(pnr)}", cancellationToken);

    /// <summary>What cancelling the ticket now would refund; the rule stays on the server.</summary>
    public Task<RefundQuoteDto> GetRefundQuoteAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        GetAsync<RefundQuoteDto>($"api/tickets/{ticketId}/refund-quote", cancellationToken);

    public async Task<TicketCancellationDto> CancelTicketAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsync($"api/tickets/{ticketId}/cancel", content: null, cancellationToken);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<TicketCancellationDto>(ApiJson.Options, cancellationToken))!;
    }

    /// <summary>The ticket PDF; its file name comes from Content-Disposition (exposed by the API's CORS policy).</summary>
    public async Task<DownloadedFile> GetTicketPdfAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync($"api/tickets/{ticketId}/pdf", cancellationToken);
        await EnsureSuccessAsync(response);
        var disposition = response.Content.Headers.ContentDisposition;
        var fileName = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"');
        return new DownloadedFile(
            string.IsNullOrWhiteSpace(fileName) ? DownloadedFile.DefaultTicketName : fileName,
            response.Content.Headers.ContentType?.MediaType ?? "application/pdf",
            await response.Content.ReadAsByteArrayAsync(cancellationToken));
    }

    public async Task<AuthResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await http.PostAsJsonAsync("api/auth/change-password", request, ApiJson.Options, cancellationToken);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options, cancellationToken))!;
    }

    internal static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await ApiException.FromResponseAsync(response);
        }
    }

    private async Task<T> GetAsync<T>(string url, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(url, cancellationToken);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<T>(ApiJson.Options, cancellationToken))!;
    }

    /// <summary>A request with an optional JSON body whose answer is read as <typeparamref name="T"/>.</summary>
    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken cancellationToken)
    {
        using var response = await SendRawAsync(method, url, body, cancellationToken);
        return (await response.Content.ReadFromJsonAsync<T>(ApiJson.Options, cancellationToken))!;
    }

    /// <summary>A request whose success has no body (204).</summary>
    private async Task SendAsync(HttpMethod method, string url, CancellationToken cancellationToken)
    {
        using var response = await SendRawAsync(method, url, body: null, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string url, object? body, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(method, url)
        {
            Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: ApiJson.Options),
        };
        var response = await http.SendAsync(message, cancellationToken);
        try
        {
            await EnsureSuccessAsync(response);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
