using System.Globalization;
using System.Text;

namespace BusTicket.Web.Api;

/// <summary>Builds API query strings: invariant formatting, escaped values, empty values left out.</summary>
public static class QueryString
{
    public static string Build(string path, params (string Name, string? Value)[] parameters)
    {
        var builder = new StringBuilder(path);
        var separator = '?';
        foreach (var (name, value) in parameters)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            builder.Append(separator).Append(name).Append('=').Append(Uri.EscapeDataString(value.Trim()));
            separator = '&';
        }

        return builder.ToString();
    }

    public static string? Day(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
