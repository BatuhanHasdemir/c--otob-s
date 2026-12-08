// Marks the page as being at its very top (html[data-at-top]). The app bar is frosted glass on every page; on the
// home page, while the hero's film is right under it, it turns fully clear so the bar and the hero read as one
// (css/app.css, "App bar"). A classic script in <head>, like theme.js: it runs before the first paint, so the clear
// bar never flashes in as glass. Without it the bar simply stays glass everywhere.
(() => {
    const root = document.documentElement;
    let queued = false;

    function update() {
        queued = false;
        root.toggleAttribute('data-at-top', window.scrollY <= 4);
    }

    window.addEventListener('scroll', () => {
        if (!queued) {
            queued = true;
            requestAnimationFrame(update);
        }
    }, { passive: true });

    update();
})();
