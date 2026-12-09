using System.Globalization;
using BusTicket.Web;
using BusTicket.Web.Api;
using BusTicket.Web.Auth;
using BusTicket.Web.Layout;
using BusTicket.Web.Map;
using BusTicket.Web.Ui;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;

// Turkish formatting everywhere, whatever the browser language is (times are converted explicitly, see Display).
CultureInfo.DefaultThreadCurrentCulture = Display.Turkish;
CultureInfo.DefaultThreadCurrentUICulture = Display.Turkish;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// "Authorization failed" for anonymous visitors is normal UI flow (AuthorizeView), not worth a console line.
builder.Logging.AddFilter("Microsoft.AspNetCore.Authorization", LogLevel.Warning);

var apiAddress = ApiAddress.Resolve(builder.Configuration, builder.HostEnvironment.BaseAddress);

// Session (PLAN.md §7). In WebAssembly there is one user per app instance, so these are singletons.
// The auth endpoints use a plain HttpClient; everything else goes through AuthMessageHandler.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ISessionStorage, BrowserSessionStorage>();
builder.Services.AddSingleton<IAuthApi>(_ => new AuthApi(new HttpClient { BaseAddress = apiAddress }));
builder.Services.AddSingleton<SessionManager>();
builder.Services.AddSingleton(services => new BusTicketApi(
    new HttpClient(new AuthMessageHandler(services.GetRequiredService<SessionManager>()) { InnerHandler = new HttpClientHandler() })
    {
        BaseAddress = apiAddress,
    }));
builder.Services.AddSingleton<CityCache>();
builder.Services.AddSingleton<RouteNetworkCache>();
builder.Services.AddSingleton<HighlightsCache>();

// The home page's map (phase 11) is a static file of this app, not an API call.
builder.Services.AddSingleton(new TurkeyMapSource(new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) }));
builder.Services.AddSingleton<IFileDownloader, BrowserFileDownloader>();
builder.Services.AddSingleton<IThemeStore, BrowserThemeStore>();

// Where a panel's tab highlight was when its page closed, so the next panel page slides it over (phase 16).
builder.Services.AddSingleton<PanelTabMemory>();

// Client-side authorization only shapes the UI; the API authorizes every request itself.
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddSingleton<AuthenticationStateProvider, JwtAuthenticationStateProvider>();

builder.Services.AddMudServices();
builder.Services.AddTransient<MudBlazor.MudLocalizer, TurkishMudLocalizer>();

await builder.Build().RunAsync();
