using Microsoft.JSInterop;

namespace BusTicket.Web.Ui;

/// <summary>The colour theme of the whole client.</summary>
public enum ThemeMode
{
    Light,
    Dark,
}

/// <summary>How a <see cref="ThemeMode"/> is stored in the browser and offered in the app bar.</summary>
public static class ThemeModes
{
    /// <summary>The stored words; wwwroot/js/theme.js uses the same ones.</summary>
    public const string LightValue = "light";

    public const string DarkValue = "dark";

    /// <summary>Anything but "dark" (nothing stored yet, an old or edited value) is the default, light.</summary>
    public static ThemeMode Parse(string? stored) => stored == DarkValue ? ThemeMode.Dark : ThemeMode.Light;

    public static string ToStored(ThemeMode mode) => mode == ThemeMode.Dark ? DarkValue : LightValue;

    public static ThemeMode Other(ThemeMode mode) => mode == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark;

    /// <summary>Accessible name of the app bar switch: what pressing it does.</summary>
    public static string SwitchLabel(ThemeMode current) =>
        current == ThemeMode.Dark ? "Aydınlık temaya geç" : "Karanlık temaya geç";
}

/// <summary>Where the chosen theme is kept.</summary>
public interface IThemeStore
{
    ThemeMode Load();

    /// <summary>Remembers <paramref name="mode"/> and applies it to the page's own styles (html[data-theme]).</summary>
    void Save(ThemeMode mode);

    /// <summary>
    /// Starts the animated switch: completes once the page holds a picture of the current theme, so the new one can
    /// be rendered under it. Completes at once where there is no animation.
    /// </summary>
    Task BeginSwitchAsync();

    /// <summary>The new theme is rendered: the switch's animation may play.</summary>
    void EndSwitch();
}

/// <summary>
/// <see cref="IThemeStore"/> on top of wwwroot/js/theme.js. The calls are synchronous (in-process in WebAssembly), so the
/// layout's first render already uses the stored theme instead of switching to it a moment later. The theme is only a
/// preference: if the script did not load, the app stays light rather than failing to render its layout.
/// </summary>
public sealed class BrowserThemeStore(IJSRuntime js) : IThemeStore
{
    private IJSInProcessRuntime Runtime => (IJSInProcessRuntime)js;

    public ThemeMode Load()
    {
        try
        {
            return ThemeModes.Parse(Runtime.Invoke<string?>("busTicketTheme.get"));
        }
        catch (JSException)
        {
            return ThemeMode.Light;
        }
    }

    public void Save(ThemeMode mode)
    {
        try
        {
            Runtime.InvokeVoid("busTicketTheme.set", ThemeModes.ToStored(mode));
        }
        catch (JSException)
        {
            // Not remembered; MudBlazor's palette still follows the switch for this visit.
        }
    }

    public async Task BeginSwitchAsync()
    {
        try
        {
            await js.InvokeVoidAsync("busTicketTheme.beginSwitch");
        }
        catch (JSException)
        {
            // No animation: the theme still switches.
        }
    }

    public void EndSwitch()
    {
        try
        {
            Runtime.InvokeVoid("busTicketTheme.endSwitch");
        }
        catch (JSException)
        {
            // The page lets the switch play on its own after a moment.
        }
    }
}
