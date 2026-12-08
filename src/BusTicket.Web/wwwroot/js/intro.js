// The film of Components/HeroScene.razor (the home hero, and the frame beside sign-in and sign-up). Each theme has a
// reel of short, muted clips that play one after another; the last one hands over to the first again. Only the
// current theme's reel is touched: its current clip is downloaded (its src is set on first use) and played, and the
// clip after it is fetched while that one plays. Near the end of a clip the next one starts on top of it and fades
// in (CSS); if the next one is not ready yet, the current clip simply plays again. A reel of one clip loops.
// Switching the theme pauses the old reel and starts the other; CSS crossfades them. Off screen the film pauses.
// A clip the CSS hides (the sign-in frame on a narrow screen) is not loaded. With prefers-reduced-motion or data
// saver no clip is loaded at all: the still frame behind them (the CSS background of .scene) stays.

// Seconds before the end of a clip at which the next one starts; a little longer than the CSS fade (900 ms).
const handover = 1.2;

// How long the outgoing clip keeps playing under the incoming one.
const fadeMs = 1000;

export function start(scene) {
    if (!scene) {
        return { dispose() { } };
    }

    const root = document.documentElement;
    const films = [...scene.querySelectorAll('video[data-src]')];
    const reels = {
        light: films.filter(film => film.dataset.themeName === 'light'),
        dark: films.filter(film => film.dataset.themeName === 'dark'),
    };
    const position = { light: 0, dark: 0 };
    const timers = new Set();
    const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches
        || navigator.connection?.saveData === true;
    let inView = true;

    const currentTheme = () => (root.dataset.theme === 'dark' ? 'dark' : 'light');
    const current = theme => reels[theme][position[theme]];
    const next = theme => reels[theme][(position[theme] + 1) % reels[theme].length];

    function load(film) {
        if (!film.hasAttribute('src')) {
            film.preload = 'auto';
            film.src = film.dataset.src;
        }
    }

    for (const [theme, reel] of Object.entries(reels)) {
        reel.forEach((film, i) => {
            film.muted = true; // autoplay is only allowed without sound
            film.loop = reel.length === 1;
            film.classList.toggle('is-current', i === 0);
            film.addEventListener('playing', () => film.classList.add('is-ready'), { once: true });

            if (reel.length > 1) {
                film.addEventListener('timeupdate', () => {
                    if (film === current(theme) && film.duration - film.currentTime <= handover) {
                        advance(theme);
                    }
                });

                // The next clip was not ready in time: play this one again and try at its next end.
                film.addEventListener('ended', () => {
                    if (film === current(theme)) {
                        film.currentTime = 0;
                        sync();
                    }
                });
            }
        });
    }

    function advance(theme) {
        const outgoing = current(theme);
        const incoming = next(theme);

        // HAVE_FUTURE_DATA: it can start now without stalling.
        if (incoming.readyState < 3) {
            return;
        }

        position[theme] = (position[theme] + 1) % reels[theme].length;
        incoming.currentTime = 0;
        outgoing.classList.remove('is-current');
        outgoing.classList.add('is-leaving');
        incoming.classList.add('is-current');

        const timer = setTimeout(() => {
            timers.delete(timer);
            outgoing.classList.remove('is-leaving');
            outgoing.pause();
            outgoing.currentTime = 0;
        }, fadeMs);
        timers.add(timer);

        sync();
    }

    function sync() {
        const theme = currentTheme();

        for (const film of films) {
            if (film.classList.contains('is-leaving')) {
                continue; // it plays on under the incoming clip until the fade ends
            }

            const shown = film.getClientRects().length > 0;
            const wanted = !still && inView && shown
                && film.dataset.themeName === theme && film === current(film.dataset.themeName);

            if (!wanted) {
                film.pause();
                continue;
            }

            load(film);

            // Refused autoplay (a browser setting) or a missing file: the still frame stays.
            film.play().catch(() => { });

            if (reels[theme].length > 1) {
                load(next(theme));
            }
        }
    }

    const visibility = new IntersectionObserver(([entry]) => {
        inView = entry.isIntersecting;
        sync();
    });

    const themeWatch = new MutationObserver(sync);

    // The breakpoint where the sign-in frame hides its film (css/app.css, "Narrow screens").
    const narrow = window.matchMedia('(max-width: 959.98px)');
    narrow.addEventListener('change', sync);

    visibility.observe(scene);
    themeWatch.observe(root, { attributes: true, attributeFilter: ['data-theme'] });
    sync();

    return {
        dispose() {
            visibility.disconnect();
            themeWatch.disconnect();
            narrow.removeEventListener('change', sync);
            timers.forEach(clearTimeout);
            films.forEach(film => film.pause());
        },
    };
}
