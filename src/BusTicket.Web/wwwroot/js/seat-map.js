document.addEventListener("keydown", event => {
    const seat = event.target.closest(".bus > .seat-grid > button.seat:enabled");
    if (!seat || event.altKey || event.ctrlKey || event.metaKey) return;
    const direction = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -1, ArrowDown: 1 }[event.key];
    if (!direction) return;

    event.preventDefault();
    const horizontal = event.key === "ArrowLeft" || event.key === "ArrowRight";
    const axis = horizontal ? "gridColumnStart" : "gridRowStart";
    const line = horizontal ? "gridRowStart" : "gridColumnStart";
    let nearest;
    let distance = Infinity;
    for (const candidate of seat.parentElement.querySelectorAll("button.seat:enabled")) {
        if (candidate.style[line] !== seat.style[line]) continue;
        const delta = (candidate.style[axis] - seat.style[axis]) * direction;
        if (delta > 0 && delta < distance) {
            nearest = candidate;
            distance = delta;
        }
    }
    nearest?.focus();
});
