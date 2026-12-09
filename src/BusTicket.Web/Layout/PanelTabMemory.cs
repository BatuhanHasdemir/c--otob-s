namespace BusTicket.Web.Layout;

/// <summary>
/// The tab a panel page showed when it closed (phase 16). Every panel page draws its own <c>PanelNav</c>, so a click
/// on another tab replaces the whole bar; the new bar asks here where the highlight was and slides it over from there
/// instead of letting it jump. Only a move that happens at once counts: coming back to the panel from another page
/// later on shows the highlight in place.
/// </summary>
public sealed class PanelTabMemory
{
    /// <summary>How soon after a panel page closes the next one may still slide from its tab.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

    private Left? _left;

    /// <summary>A panel page with the tabs <paramref name="label"/> closed showing <paramref name="href"/> as current.</summary>
    public void Leave(string label, string? href, DateTimeOffset at) =>
        _left = href is null ? null : new Left(label, href, at);

    /// <summary>
    /// The tab the highlight of a new <paramref name="label"/> bar slides from to <paramref name="href"/>, or
    /// <c>null</c> to show it in place: no panel page closed just before, it was another panel, or the tab is the
    /// same. Answers once; the next bar starts afresh.
    /// </summary>
    public string? SlideFrom(string label, string? href, DateTimeOffset now)
    {
        var left = _left;
        _left = null;

        if (left is null || href is null || left.Label != label || left.Href == href)
        {
            return null;
        }

        var elapsed = now - left.At;
        return elapsed >= TimeSpan.Zero && elapsed <= Window ? left.Href : null;
    }

    private sealed record Left(string Label, string Href, DateTimeOffset At);
}
