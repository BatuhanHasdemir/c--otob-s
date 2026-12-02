namespace BusTicket.Domain.Bookings;

/// <summary>
/// PNR format (PLAN.md §6.3): 6 characters from the plan's alphabet, which leaves out the easily
/// confused 0/O and 1/I. Generation lives in the application layer behind <c>IPnrGenerator</c>.
/// </summary>
public static class BookingReference
{
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 6;

    public static bool IsWellFormed(string? value) =>
        value is { Length: Length } && value.All(c => Alphabet.Contains(c, StringComparison.Ordinal));

    /// <summary>Upper-cases and trims user input; the result may still be malformed.</summary>
    public static string Normalize(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
}
