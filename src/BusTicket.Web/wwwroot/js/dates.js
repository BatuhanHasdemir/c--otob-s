// Date strip under the search box (Components/TripDateStrip.razor), imported as a module when the strip first shows.
// The strip is one scrolling row of day cards: show() brings the chosen day into view and keeps the arrow buttons in
// step with the scroll position, scroll() moves the row by most of its width. Without this file the row still
// scrolls by touch, trackpad and keyboard.

const watched = new WeakSet();

function update(list) {
    const frame = list.parentElement;
    const max = list.scrollWidth - list.clientWidth;
    frame.dataset.atStart = String(list.scrollLeft <= 1);
    frame.dataset.atEnd = String(list.scrollLeft >= max - 1);
}

export function show(list) {
    if (!list) {
        return;
    }

    if (!watched.has(list)) {
        watched.add(list);
        list.addEventListener('scroll', () => update(list), { passive: true });
        new ResizeObserver(() => update(list)).observe(list);
    }

    const current = list.querySelector('[aria-current]');
    if (current) {
        // Centre the chosen day without scrolling the page itself (scrollIntoView would).
        list.scrollLeft = current.offsetLeft - (list.clientWidth - current.offsetWidth) / 2;
    }

    update(list);
}

export function scroll(list, direction) {
    if (list) {
        const smooth = !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        list.scrollBy({ left: direction * list.clientWidth * 0.8, behavior: smooth ? 'smooth' : 'auto' });
    }
}
