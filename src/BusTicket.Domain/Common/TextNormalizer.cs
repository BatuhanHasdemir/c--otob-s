using System.Globalization;

namespace BusTicket.Domain.Common;

/// <summary>
/// Name clean-up and comparison keys. Names are compared case-insensitively using Turkish casing
/// rules (i ↔ İ, ı ↔ I), so "kamil koç" and "KAMİL KOÇ" are the same company.
/// </summary>
public static class TextNormalizer
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Trims and collapses inner whitespace runs to a single space.</summary>
    public static string CleanName(string value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The uniqueness key of a name: cleaned and upper-cased with Turkish rules.</summary>
    public static string NormalizeName(string value) => CleanName(value).ToUpper(Turkish);

    /// <summary>Cleans a name and checks its length; throws <see cref="DomainException"/> otherwise.</summary>
    public static string RequireName(string value, int minLength, int maxLength, string errorCode)
    {
        var cleaned = CleanName(value);
        if (cleaned.Length < minLength || cleaned.Length > maxLength)
        {
            throw new DomainException(
                errorCode, $"Name must be between {minLength} and {maxLength} characters.");
        }

        return cleaned;
    }
}
