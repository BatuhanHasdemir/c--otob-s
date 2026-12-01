using System.Text.RegularExpressions;
using BusTicket.Domain.Common;

namespace BusTicket.Domain.Fleet;

/// <summary>
/// Turkish licence plates: province code 01–81, 1–3 letters, 2–5 digits (e.g. "34 ABC 123").
/// Plates are stored in compact form ("34ABC123") so that "34 abc 123" and "34-ABC-123" are the same plate.
/// </summary>
public static partial class PlateNumbers
{
    public const string ErrorCode = "invalid_plate_number";
    public const int MaxLength = 10;

    public static string Normalize(string input)
    {
        var compact = new string((input ?? string.Empty)
            .Where(c => !char.IsWhiteSpace(c) && c != '-')
            .Select(char.ToUpperInvariant)
            .ToArray());

        if (!PlatePattern().IsMatch(compact))
        {
            throw new DomainException(ErrorCode, "Plate number must look like '34 ABC 123'.");
        }

        return compact;
    }

    /// <summary>Formats a normalized plate for display: "34ABC123" → "34 ABC 123".</summary>
    public static string Format(string normalized)
    {
        var match = PlatePattern().Match(normalized);
        return match.Success
            ? $"{match.Groups["province"].Value} {match.Groups["letters"].Value} {match.Groups["digits"].Value}"
            : normalized;
    }

    [GeneratedRegex("^(?<province>0[1-9]|[1-7][0-9]|8[01])(?<letters>[A-Z]{1,3})(?<digits>[0-9]{2,5})$", RegexOptions.CultureInvariant)]
    private static partial Regex PlatePattern();
}
