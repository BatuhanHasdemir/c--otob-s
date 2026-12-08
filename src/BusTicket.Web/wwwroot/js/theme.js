// Colour theme of the client: light (default) or dark, chosen with the switch in the app bar and kept in localStorage.
// Loaded as a classic script in <head>, before the stylesheets, so the very first paint (the boot screen included)
// already has the stored theme and never flashes the other one. Layout/MainLayout.razor reads and writes it through
// BusTicket.Web.Ui.BrowserThemeStore; the words "light" and "dark" match Ui/ThemeModes.
(() => {
    const storageKey = 'busticket.theme';
    const barColours = { light: '#ffffff', dark: '#151020' };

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

    // A switch of theme, where the browser has view transitions and motion is welcome: the new colours spread in a
    // circle from the switch over a picture of the old ones. beginSwitch resolves once that picture is taken; the
    // layout then renders the new theme (MudBlazor's palette and html[data-theme]) and calls endSwitch, and the circle
    // opens. Without support, or if the layout never answers, the theme simply changes.
    let finishSwitch = null;

    function beginSwitch() {
        const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        if (typeof document.startViewTransition !== 'function' || still || document.hidden) {
            return Promise.resolve();
        }

        const button = document.querySelector('.appbar-theme');
        const box = button?.getBoundingClientRect();
        const x = box ? box.left + box.width / 2 : window.innerWidth - 48;
        const y = box ? box.top + box.height / 2 : 32;
        const radius = Math.hypot(Math.max(x, window.innerWidth - x), Math.max(y, window.innerHeight - y));

        return new Promise(ready => {
            let transition;
            try {
                transition = document.startViewTransition(() => new Promise(done => {
                    finishSwitch = done;
                    setTimeout(done, 800);
                    ready();
                }));
            } catch {
                ready();
                return;
            }

            setTimeout(ready, 400); // a skipped transition must not hold the switch
            transition.ready.then(() => {
                document.documentElement.animate(
                    { clipPath: [`circle(0px at ${x}px ${y}px)`, `circle(${radius}px at ${x}px ${y}px)`] },
                    { duration: 560, easing: 'cubic-bezier(0.23, 1, 0.32, 1)', pseudoElement: '::view-transition-new(root)' });
            }).catch(() => { });
            transition.finished.catch(() => { });
        });
    }

    function endSwitch() {
        finishSwitch?.();
        finishSwitch = null;
    }

    window.busTicketTheme = {
        get: read,
        beginSwitch,
        endSwitch,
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
