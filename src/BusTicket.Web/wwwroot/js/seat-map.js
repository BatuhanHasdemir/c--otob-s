// Arrow keys move the focus to the nearest free seat in that direction on the same line of the map. The stylesheet
// places the seats (grid-row and grid-column from the --r, --c and --cr variables, swapped when the bus is turned on a
// wide screen), so positions are read from the computed style: the keys follow what is on screen in both layouts.
document.addEventListener("keydown", event => {
    const seat = event.target.closest(".bus > .seat-grid > button.seat:enabled");
    if (!seat || event.altKey || event.ctrlKey || event.metaKey) return;
    const direction = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -1, ArrowDown: 1 }[event.key];
    if (!direction) return;

    event.preventDefault();
    const horizontal = event.key === "ArrowLeft" || event.key === "ArrowRight";
    const place = element => {
        const style = getComputedStyle(element);
        const row = parseInt(style.gridRowStart, 10);
        const column = parseInt(style.gridColumnStart, 10);
        return horizontal ? { axis: column, line: row } : { axis: row, line: column };
    };
    const from = place(seat);
    let nearest;
    let distance = Infinity;
    for (const candidate of seat.parentElement.querySelectorAll("button.seat:enabled")) {
        const to = place(candidate);
        if (to.line !== from.line) continue;
        const delta = (to.axis - from.axis) * direction;
        if (delta > 0 && delta < distance) {
            nearest = candidate;
            distance = delta;
        }
    }
    nearest?.focus();
});
