using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Ui;

/// <summary>City autocomplete filter: ignores case and Turkish letters, names starting with the text first.</summary>
public static class CitySearch
{
    public static IReadOnlyList<CityDto> Filter(IReadOnlyList<CityDto> cities, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return cities;
        }

        var key = Display.Fold(text);
        return cities
            .Where(c => Display.Fold(c.Name).Contains(key, StringComparison.Ordinal))
            .OrderBy(c => Display.Fold(c.Name).StartsWith(key, StringComparison.Ordinal) ? 0 : 1)
            .ToList();
    }
}
