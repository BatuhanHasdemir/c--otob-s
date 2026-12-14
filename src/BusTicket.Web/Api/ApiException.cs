using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusTicket.Web.Api;

/// <summary>JSON settings matching the API (camelCase, enums as names).</summary>
public static class ApiJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}

/// <summary>
/// A non-success API response, read from its ProblemDetails body: the stable <see cref="Code"/> decides the
/// Turkish message shown to the user (see <see cref="ErrorMessages"/>).
/// </summary>
public sealed class ApiException(
    HttpStatusCode status,
    string? code,
    string? detail,
    IReadOnlyList<int> seatNumbers,
    IReadOnlyList<DateOnly> dates,
    IReadOnlyDictionary<string, string[]> fieldErrors)
    : Exception(detail ?? $"API request failed with {(int)status}.")
{
    /// <summary>Extensions that name calendar days: a bus schedule conflict and trips in the past.</summary>
    private static readonly string[] DateExtensions = ["conflictingDates", "pastDates"];

    public HttpStatusCode Status { get; } = status;

    public bool Malformed { get; private init; }
    public Guid? PurchaseId { get; private init; }
    public int? LegIndex { get; private init; }

    public string? Code { get; } = code;

    /// <summary>Seats named by seat-related errors (<c>seatNumbers</c> extension).</summary>
    public IReadOnlyList<int> SeatNumbers { get; } = seatNumbers;

    /// <summary>Days named by trip schedule errors (<c>conflictingDates</c> or <c>pastDates</c> extension), in order.</summary>
    public IReadOnlyList<DateOnly> Dates { get; } = dates;

    /// <summary>Validation errors per field (<c>errors</c> extension of a 400).</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; } = fieldErrors;

    public static async Task<ApiException> FromResponseAsync(HttpResponseMessage response)
    {
        bool malformed = false;
        string? code = null;
        Guid? purchaseId = null;
        int? legIndex = null;
        string? detail = null;
        var seats = new List<int>();
        var dates = new SortedSet<DateOnly>();
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var body = await response.Content.ReadAsStringAsync();
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    code = TryString(root, "code");
                    if (Guid.TryParse(TryString(root, "purchaseId"), out var id) && id != Guid.Empty)
                        purchaseId = id;
                    else if (root.TryGetProperty("purchaseId", out var invalidId) && invalidId.ValueKind != JsonValueKind.Null)
                        malformed = true;
                    if (root.TryGetProperty("legIndex", out var leg) && leg.ValueKind == JsonValueKind.Number && leg.TryGetInt32(out var index) && index is 1 or 2)
                        legIndex = index;
                    else if (leg.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
                        malformed = true;
                    detail = TryString(root, "detail");
                    if (root.TryGetProperty("seatNumbers", out var seatArray) && seatArray.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in seatArray.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var seat) && seat > 0)
                                seats.Add(seat);
                            else malformed = true;
                        }
                    }

                    else if (seatArray.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
                        malformed = true;

                    foreach (var name in DateExtensions)
                    {
                        if (root.TryGetProperty(name, out var dateArray) && dateArray.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in dateArray.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String))
                            {
                                if (DateOnly.TryParseExact(
                                        item.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                                {
                                    dates.Add(date);
                                }
                            }
                        }
                    }

                    if (root.TryGetProperty("errors", out var errorObject) && errorObject.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in errorObject.EnumerateObject())
                        {
                            if (field.Value.ValueKind != JsonValueKind.Array)
                            {
                                malformed = true;
                                continue;
                            }
                            var messages = field.Value.EnumerateArray()
                                .Where(item => item.ValueKind == JsonValueKind.String)
                                .Select(item => item.GetString()!).Where(message => !string.IsNullOrWhiteSpace(message)).ToArray();
                            if (messages.Length != field.Value.GetArrayLength()) malformed = true;
                            if (messages.Length > 0) errors[field.Name] = messages;
                        }
                    }
                    else if (errorObject.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
                        malformed = true;
                }
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            malformed = true;
            // Not ProblemDetails (e.g. a proxy error page): the HTTP status alone decides the message.
        }

        return new ApiException(response.StatusCode, code, detail, seats, dates.ToList(), errors)
        {
            Malformed = malformed || string.IsNullOrWhiteSpace(code),
            PurchaseId = purchaseId,
            LegIndex = legIndex,
        };
    }

    private static string? TryString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
