// The home page's sections below the search (phase 15), imported as a module by Pages/Home.razor and the deals rail.
// A rail is one scrolling row of cards: its frame carries data-at-start / data-at-end so the arrow buttons hide at
// the ends, and the arrows move it by most of its width. Without this file the row still scrolls by touch, trackpad,
// shift + wheel and Tab. scrollTo() brings a section into view below the app bar (the sections set scroll-margin-top).

const watched = new WeakSet();

function reduced() {
    return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

function update(list) {
    const frame = list.parentElement;
    const max = list.scrollWidth - list.clientWidth;
    frame.dataset.atStart = String(list.scrollLeft <= 1);
    frame.dataset.atEnd = String(list.scrollLeft >= max - 1);
}

export function watchRail(list) {
    if (!list) {
        return;
    }

    if (!watched.has(list)) {
        watched.add(list);
        list.addEventListener('scroll', () => update(list), { passive: true });
        new ResizeObserver(() => update(list)).observe(list);
    }

    update(list);
}

// A new filter shows other cards: start again from the first one, without an animated jump.
export function resetRail(list) {
    if (!list) {
        return;
    }

    list.scrollLeft = 0;
    watchRail(list);
}

export function scrollRail(list, direction) {
    if (list) {
        list.scrollBy({ left: direction * list.clientWidth * 0.85, behavior: reduced() ? 'auto' : 'smooth' });
    }
}

export function scrollTo(id) {
    const target = document.getElementById(id);
    if (target) {
        target.scrollIntoView({ behavior: reduced() ? 'auto' : 'smooth', block: 'start' });
    }
}

// Arriving from another page with "/#sss" and the like: the sections render after their data, so the browser's own
// jump happened before they existed.
export function scrollToHash() {
    const id = decodeURIComponent(location.hash.slice(1));
    const target = id ? document.getElementById(id) : null;
    if (target) {
        target.scrollIntoView({ block: 'start' });
    }
}
