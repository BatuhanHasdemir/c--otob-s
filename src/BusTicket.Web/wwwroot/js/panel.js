// The panels' tabs (Components/PanelNav.razor, phase 16). The highlight is a copy of the tabs in the active colours
// (.panel-nav__active) clipped to the current tab. place() puts the clip on the current tab: starting from the tab the
// previous panel page showed, so the highlight slides across and the words change colour exactly where it passes, or
// straight there. A classic script like theme.js: PanelNav calls it synchronously right after Blazor has drawn the bar,
// before the browser paints, so the first frame already shows the highlight where it starts. Without this file the
// current tab keeps a highlight of its own (css/app.css), only it does not slide.
(() => {
    'use strict';

    const watched = new WeakSet();

    function reduced() {
        return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    }

    function tab(list, href) {
        if (href == null) {
            return null;
        }

        for (const link of list.querySelectorAll(':scope > a.panel-nav__link')) {
            if (link.getAttribute('href') === href) {
                return link;
            }
        }

        return null;
    }

    // inset() from each edge of the list to the tab's box, with the tab's own corners.
    function clip(list, link) {
        const top = link.offsetTop;
        const left = link.offsetLeft;
        const right = list.clientWidth - left - link.offsetWidth;
        const bottom = list.clientHeight - top - link.offsetHeight;
        const radius = getComputedStyle(link).borderTopLeftRadius;
        return `inset(${top}px ${right}px ${bottom}px ${left}px round ${radius})`;
    }

    // Set without a transition. Reading the style back makes it the value the next change starts from.
    function jump(active, value) {
        active.style.transition = 'none';
        active.style.clipPath = value;
        void getComputedStyle(active).clipPath;
        active.style.transition = '';
    }

    // On a phone the bar scrolls sideways: the current tab is brought into sight.
    function reveal(list, link) {
        const bar = list.parentElement;
        if (bar.scrollWidth <= bar.clientWidth) {
            return;
        }

        const pad = 12;
        const start = list.offsetLeft + link.offsetLeft;
        const end = start + link.offsetWidth;
        if (start - pad < bar.scrollLeft) {
            bar.scrollLeft = start - pad;
        } else if (end + pad > bar.scrollLeft + bar.clientWidth) {
            bar.scrollLeft = end + pad - bar.clientWidth;
        }
    }

    // Tabs that wrap onto another line, a wider window or larger text move the tabs: the highlight follows at once.
    // The observer's first call (the size it was started with) changes nothing, so it does not cut a slide short.
    function watch(list) {
        if (watched.has(list)) {
            return;
        }

        watched.add(list);
        let width = list.clientWidth;
        let height = list.clientHeight;
        const observer = new ResizeObserver(() => {
            if (!list.isConnected) {
                observer.disconnect();
                return;
            }

            if (list.clientWidth === width && list.clientHeight === height) {
                return;
            }

            width = list.clientWidth;
            height = list.clientHeight;
            const current = list.querySelector(':scope > a.is-current');
            const active = list.querySelector(':scope > .panel-nav__active');
            if (current && active) {
                jump(active, clip(list, current));
            }
        });
        observer.observe(list);
    }

    function place(list, fromHref) {
        const active = list?.querySelector(':scope > .panel-nav__active');
        if (!active) {
            return;
        }

        const current = list.querySelector(':scope > a.is-current');
        if (!current) {
            delete list.dataset.pill;
            return;
        }

        reveal(list, current);
        const to = clip(list, current);
        const from = reduced() ? null : tab(list, fromHref);
        if (from && from !== current) {
            jump(active, clip(list, from));
            active.style.clipPath = to;
        } else {
            jump(active, to);
        }

        list.dataset.pill = '';
        watch(list);
    }

    window.busTicketPanel = { place };
})();
