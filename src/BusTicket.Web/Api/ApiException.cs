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

    public string? Code { get; } = code;

    /// <summary>Seats named by seat-related errors (<c>seatNumbers</c> extension).</summary>
    public IReadOnlyList<int> SeatNumbers { get; } = seatNumbers;

    /// <summary>Days named by trip schedule errors (<c>conflictingDates</c> or <c>pastDates</c> extension), in order.</summary>
    public IReadOnlyList<DateOnly> Dates { get; } = dates;

    /// <summary>Validation errors per field (<c>errors</c> extension of a 400).</summary>
    public IReadOnlyDictionary<string, string[]> FieldErrors { get; } = fieldErrors;

    public static async Task<ApiException> FromResponseAsync(HttpResponseMessage response)
    {
        string? code = null;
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
                    detail = TryString(root, "detail");
                    if (root.TryGetProperty("seatNumbers", out var seatArray) && seatArray.ValueKind == JsonValueKind.Array)
                    {
                        seats.AddRange(seatArray.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Number).Select(e => e.GetInt32()));
                    }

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
                        foreach (var field in errorObject.EnumerateObject().Where(f => f.Value.ValueKind == JsonValueKind.Array))
                        {
                            errors[field.Name] = field.Value.EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToArray();
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Not ProblemDetails (e.g. a proxy error page): the HTTP status alone decides the message.
        }

        return new ApiException(response.StatusCode, code, detail, seats, dates.ToList(), errors);
    }

    private static string? TryString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
