// Decorative pointer effects for the night theme. The listeners are delegated to the document, so Blazor can add
// and remove elements freely and no .NET interop is needed.
//   [data-spotlight]  its child .spot (a soft light) follows the cursor.
//   [data-tilt]       the element leans a few degrees towards the cursor and eases back when it leaves.
// Only for real pointers with hover; the tilt is skipped when the user prefers reduced motion. The transform is
// written to the moving element itself (not through an inherited CSS variable) so no other element restyles.
(() => {
    const finePointer = window.matchMedia('(hover: hover) and (pointer: fine)');
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const maxTiltDegrees = 4;
    const follow = 0.12; // share of the remaining distance covered each frame: a light, interruptible spring
    const tilts = new Map();

    function onPointerMove(event) {
        if (!finePointer.matches || !(event.target instanceof Element)) {
            return;
        }

        const spotlight = event.target.closest('[data-spotlight]');
        const spot = spotlight?.querySelector(':scope > .spot');
        if (spot) {
            const box = spotlight.getBoundingClientRect();
            spot.style.transform = `translate(${event.clientX - box.left}px, ${event.clientY - box.top}px)`;
        }

        const tilt = reducedMotion.matches ? null : event.target.closest('[data-tilt]');
        if (tilt) {
            const box = tilt.getBoundingClientRect();
            const x = (event.clientX - box.left) / box.width - 0.5;
            const y = (event.clientY - box.top) / box.height - 0.5;
            aim(tilt, -y * maxTiltDegrees, x * maxTiltDegrees);
        }
    }

    function onPointerOut(event) {
        if (!(event.target instanceof Element)) {
            return;
        }

        const tilt = event.target.closest('[data-tilt]');
        const stillInside = event.relatedTarget instanceof Node && tilt?.contains(event.relatedTarget);
        if (tilt && !stillInside) {
            aim(tilt, 0, 0);
        }
    }

    function aim(element, targetX, targetY) {
        let state = tilts.get(element);
        if (!state) {
            state = { x: 0, y: 0, targetX: 0, targetY: 0, frame: 0 };
            tilts.set(element, state);
        }

        state.targetX = targetX;
        state.targetY = targetY;
        if (!state.frame) {
            state.frame = requestAnimationFrame(() => step(element, state));
        }
    }

    function step(element, state) {
        state.x += (state.targetX - state.x) * follow;
        state.y += (state.targetY - state.y) * follow;
        const settled = Math.abs(state.targetX - state.x) < 0.01 && Math.abs(state.targetY - state.y) < 0.01;

        if (!element.isConnected || (settled && state.targetX === 0 && state.targetY === 0)) {
            element.style.transform = '';
            tilts.delete(element);
            return;
        }

        element.style.transform = `perspective(1100px) rotateX(${state.x.toFixed(2)}deg) rotateY(${state.y.toFixed(2)}deg)`;
        state.frame = settled ? 0 : requestAnimationFrame(() => step(element, state));
    }

    document.addEventListener('pointermove', onPointerMove, { passive: true });
    document.addEventListener('pointerout', onPointerOut, { passive: true });
})();
