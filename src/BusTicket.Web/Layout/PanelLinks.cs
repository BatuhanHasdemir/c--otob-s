using System.Security.Claims;
using BusTicket.Web.Auth;
using MudBlazor;

namespace BusTicket.Web.Layout;

public sealed record PanelLink(string Href, string Text, string Icon);

/// <summary>The sections of the company and platform panels (the tabs on each panel page).</summary>
public static class PanelLinks
{
    public static IReadOnlyList<PanelLink> Company { get; } =
    [
        new("firma", "Özet", Icons.Material.Filled.SpaceDashboard),
        new("firma/seferler", "Seferler", Icons.Material.Filled.Route),
        new("firma/otobusler", "Otobüsler", Icons.Material.Filled.DirectionsBus),
        new("firma/otobus-tipleri", "Otobüs tipleri", Icons.Material.Filled.EventSeat),
        new("firma/kayitlar", "İşlem kayıtları", Icons.Material.Filled.History),
    ];

    public static IReadOnlyList<PanelLink> Platform { get; } =
    [
        new("yonetim/firmalar", "Firmalar", Icons.Material.Filled.Business),
        new("yonetim/kayitlar", "İşlem kayıtları", Icons.Material.Filled.History),
    ];

    /// <summary>
    /// Where the logo leads: an admin's own panel, everyone else's passenger home page. The panels have no menu in
    /// the app bar (their tabs are on every panel page), so the logo is the way back to them from any other page.
    /// </summary>
    public static string HomeFor(ClaimsPrincipal user) =>
        user.IsInRole(JwtClaims.CompanyAdminRole) ? Company[0].Href
        : user.IsInRole(JwtClaims.PlatformAdminRole) ? Platform[0].Href
        : "";

    /// <summary>The link whose section contains the base-relative <paramref name="path"/> (longest match wins).</summary>
    public static PanelLink? Current(IEnumerable<PanelLink> links, string path)
    {
        var clean = path.Split('?', '#')[0].Trim('/');
        return links
            .Where(l => clean == l.Href || clean.StartsWith(l.Href + "/", StringComparison.Ordinal))
            .MaxBy(l => l.Href.Length);
    }
}
