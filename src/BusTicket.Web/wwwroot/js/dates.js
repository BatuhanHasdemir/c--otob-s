// Date strip under the search box (Components/TripDateStrip.razor), imported as a module when the strip first shows.
// The strip is one scrolling row of day cards: show() brings the chosen day into view, reveal() the first day that
// "Sonraki 30 gün" added, scroll() moves the row by most of its width for the arrow buttons. Once watched, the row
// keeps the arrows in step with its scroll position and lets the arrow keys, Home and End move between cards.
// Without this file the row still scrolls by touch, trackpad and Tab.

const watched = new WeakSet();

// Room left before a card that is brought into view, so it does not sit under the faded edge or the arrow.
const edge = 40;

function update(list) {
    const frame = list.parentElement;
    const max = list.scrollWidth - list.clientWidth;
    frame.dataset.atStart = String(list.scrollLeft <= 1);
    frame.dataset.atEnd = String(list.scrollLeft >= max - 1);
}

function behavior() {
    return window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
}

function onKey(list, event) {
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) {
        return;
    }

    const cards = [...list.querySelectorAll('.date-card')];
    const index = cards.indexOf(event.target);
    const next = { ArrowRight: index + 1, ArrowLeft: index - 1, Home: 0, End: cards.length - 1 }[event.key];
    if (index < 0 || next === undefined || next < 0 || next >= cards.length) {
        return;
    }

    event.preventDefault();
    cards[next].focus();
}

function watch(list) {
    if (watched.has(list)) {
        return;
    }

    watched.add(list);
    list.addEventListener('scroll', () => update(list), { passive: true });
    list.addEventListener('keydown', event => onKey(list, event));
    new ResizeObserver(() => update(list)).observe(list);
}

export function show(list) {
    if (!list) {
        return;
    }

    watch(list);
    const current = list.querySelector('[aria-current]');
    if (current) {
        // Centre the chosen day without scrolling the page itself (scrollIntoView would).
        list.scrollLeft = current.offsetLeft - (list.clientWidth - current.offsetWidth) / 2;
    }

    update(list);
}

export function reveal(list, date) {
    if (!list) {
        return;
    }

    watch(list);
    const card = list.querySelector(`[data-date="${date}"]`);
    if (card) {
        // The button that asked for the days had focus (or was replaced, leaving it on the page): hand it on to the
        // first new day, so the keyboard carries on where the new days begin.
        const active = document.activeElement;
        if (!active || active === document.body || list.closest('.date-strip')?.contains(active)) {
            card.focus({ preventScroll: true });
        }

        list.scrollTo({ left: card.offsetLeft - edge, behavior: behavior() });
    }

    update(list);
}

export function scroll(list, direction) {
    if (list) {
        list.scrollBy({ left: direction * list.clientWidth * 0.8, behavior: behavior() });
    }
}
