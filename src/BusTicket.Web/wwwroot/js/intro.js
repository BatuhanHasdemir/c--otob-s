// The home hero's film (Components/HeroScene.razor). Two muted, looping clips, one per theme; only the one for the
// current theme is downloaded (its src is set on first use) and played. Switching the theme pauses the old clip and
// starts the other; CSS crossfades them. Off screen the clip pauses. With prefers-reduced-motion or data saver no clip
// is loaded at all: the still frame behind them (the CSS background of .scene) stays.

export function start(scene) {
    if (!scene) {
        return { dispose() { } };
    }

    const root = document.documentElement;
    const films = [...scene.querySelectorAll('video[data-src]')];
    const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches
        || navigator.connection?.saveData === true;
    let inView = true;

    for (const film of films) {
        film.muted = true; // autoplay is only allowed without sound
        film.addEventListener('playing', () => film.classList.add('is-ready'), { once: true });
    }

    function sync() {
        const theme = root.dataset.theme === 'dark' ? 'dark' : 'light';

        for (const film of films) {
            const wanted = !still && inView && film.dataset.themeName === theme;

            if (!wanted) {
                film.pause();
                continue;
            }

            if (!film.hasAttribute('src')) {
                film.src = film.dataset.src;
            }

            // Refused autoplay (a browser setting) or a missing file: the still frame stays.
            film.play().catch(() => { });
        }
    }

    const visibility = new IntersectionObserver(([entry]) => {
        inView = entry.isIntersecting;
        sync();
    });

    const themeWatch = new MutationObserver(sync);

    visibility.observe(scene);
    themeWatch.observe(root, { attributes: true, attributeFilter: ['data-theme'] });
    sync();

    return {
        dispose() {
            visibility.disconnect();
            themeWatch.disconnect();
            films.forEach(film => film.pause());
        },
    };
}
