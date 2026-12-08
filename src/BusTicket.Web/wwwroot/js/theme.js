// Colour theme of the client: light (default) or dark, chosen with the switch in the app bar and kept in localStorage.
// Loaded as a classic script in <head>, before the stylesheets, so the very first paint (the boot screen included)
// already has the stored theme and never flashes the other one. Layout/MainLayout.razor reads and writes it through
// BusTicket.Web.Ui.BrowserThemeStore; the words "light" and "dark" match Ui/ThemeModes.
(() => {
    const storageKey = 'busticket.theme';
    const barColours = { light: '#ffffff', dark: '#151b27' };

    function read() {
        try {
            return localStorage.getItem(storageKey) === 'dark' ? 'dark' : 'light';
        } catch {
            return 'light'; // storage blocked by privacy settings: the default, not remembered
        }
    }

    function apply(mode) {
        document.documentElement.dataset.theme = mode;
        document.querySelector('meta[name="color-scheme"]')?.setAttribute('content', mode);
        document.querySelector('meta[name="theme-color"]')?.setAttribute('content', barColours[mode]);
    }

    window.busTicketTheme = {
        get: read,
        set(mode) {
            const value = mode === 'dark' ? 'dark' : 'light';
            try {
                localStorage.setItem(storageKey, value);
            } catch {
                // Not remembered, but still applied to this page.
            }

            apply(value);
        },
    };

    apply(read());
})();
