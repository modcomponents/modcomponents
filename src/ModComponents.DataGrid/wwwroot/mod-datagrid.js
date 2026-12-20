// ModComponents.DataGrid: the browser half of the grid. One small module, no bundler, no dependencies.
//
// It does three things C# cannot do from the server or from WebAssembly:
//  1. Reports the real height of a row in pixels. Virtualize works in pixels, but the row height comes from CSS
//     (density, pointer type, an app's own token, text size). So the grid renders a hidden probe element whose height is
//     the row height, and this module reports the probe's size and every change to it.
//  2. Listens for keys on the grid. Whether a key is handled has to be decided before the browser acts on it (an
//     arrow key would scroll, Space would page down), and Blazor cannot decide that per event. The grid is one tab stop
//     and keeps the active cell itself, so this module only decides and forwards.
//  3. Scrolls the active cell into view, including rows that are not in the page yet.

const watchers = new Map();
let nextId = 1;

/**
 * Starts watching the probe element. Returns [watcherId, height, coarse ? 1 : 0].
 * Calls dotNetRef.invokeMethodAsync("OnMetricsChanged", height, coarse) whenever the row height or pointer type changes.
 */
export function observeRowHeight(probe, dotNetRef) {
    const coarseQuery = window.matchMedia("(pointer: coarse)");
    let last = measure(probe, coarseQuery);

    const report = () => {
        const next = measure(probe, coarseQuery);
        if (next.height === last.height && next.coarse === last.coarse) return;
        last = next;
        dotNetRef.invokeMethodAsync("OnMetricsChanged", next.height, next.coarse).catch(() => { /* the component went away */ });
    };

    // The probe resizes whenever density, pointer type, the root font size or an app token changes its height.
    const resize = new ResizeObserver(report);
    resize.observe(probe);
    coarseQuery.addEventListener("change", report);

    const id = nextId++;
    watchers.set(id, () => {
        resize.disconnect();
        coarseQuery.removeEventListener("change", report);
    });

    return [id, last.height, last.coarse ? 1 : 0];
}

const handledKeys = new Set(["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Home", "End", "PageUp", "PageDown", " ", "Enter"]);

/**
 * Starts listening for keys and clicks on the grid element. Returns a watcher id for stopObserving.
 * Calls OnKeyDown(key, ctrl, shift, pageRows) for a key the grid handles and OnCellClick(row, column) for a click on a cell,
 * where row is -1 for the header.
 */
export function attachInput(root, dotNetRef) {
    const fail = () => { /* the component went away */ };

    const onKeyDown = (e) => {
        // Keys inside something the app put into a cell, or with a modifier the grid does not use, are not the grid's.
        if (e.target !== root || e.altKey || e.metaKey || !handledKeys.has(e.key)) return;
        const edge = e.key === "Home" || e.key === "End";
        if (e.ctrlKey && !edge) return;

        e.preventDefault();
        root.setAttribute("data-kbd", "");
        const h = rowHeight(root);
        const pageRows = Math.max(1, Math.floor((root.clientHeight - h) / h) - 1);
        dotNetRef.invokeMethodAsync("OnKeyDown", e.key, e.ctrlKey, e.shiftKey, pageRows).catch(fail);
    };

    const onClick = (e) => {
        const cell = e.target.closest('[role="gridcell"],[role="columnheader"]');
        if (!cell || !root.contains(cell) || cell.closest(".mod-grid-state") || !cell.hasAttribute("aria-colindex")) return;

        // A click on a header button focuses the button; the grid, not the button, holds the focus.
        if (document.activeElement !== root) root.focus({ preventScroll: true });

        const row = Number(cell.closest('[role="row"]').getAttribute("aria-rowindex")) - 2; // the header is aria-rowindex 1
        const column = Number(cell.getAttribute("aria-colindex")) - 1;
        dotNetRef.invokeMethodAsync("OnCellClick", row, column).catch(fail);
    };

    // The active cell shows a focus ring only for keyboard users: not after a click or a tap.
    const onFocus = () => { if (root.matches(":focus-visible")) root.setAttribute("data-kbd", ""); };
    const onPointerDown = () => root.removeAttribute("data-kbd");

    root.addEventListener("keydown", onKeyDown);
    root.addEventListener("click", onClick);
    root.addEventListener("focus", onFocus);
    root.addEventListener("pointerdown", onPointerDown);

    const id = nextId++;
    watchers.set(id, () => {
        root.removeEventListener("keydown", onKeyDown);
        root.removeEventListener("click", onClick);
        root.removeEventListener("focus", onFocus);
        root.removeEventListener("pointerdown", onPointerDown);
    });
    return id;
}

/**
 * Scrolls the cell at (row, column) into view. row is -1 for the header: it is always in view itself, so reaching it
 * scrolls the rows back to the top. pageRows is the number of rows a PageUp (negative) or PageDown (positive) moved,
 * and the view scrolls by as much, so the active row keeps its place on screen.
 */
export function reveal(root, row, column, pageRows) {
    const h = rowHeight(root);
    if (pageRows) root.scrollTop += pageRows * h;

    if (row < 0) {
        root.scrollTop = 0;
    } else {
        // The sticky header takes the first row's height at the top of the scrolled content.
        const top = (row + 1) * h;
        const bottom = top + h;
        if (top < root.scrollTop + h) root.scrollTop = top - h;
        else if (bottom > root.scrollTop + root.clientHeight) root.scrollTop = bottom - root.clientHeight;
    }

    // The header cell is always rendered and has the column's position and width.
    const head = root.querySelector(`.mod-grid-colhead[aria-colindex="${column + 1}"]`);
    if (!head) return;
    const box = root.getBoundingClientRect();
    const cell = head.getBoundingClientRect();
    const left = cell.left - box.left - root.clientLeft;
    const right = left + cell.width;
    // Bring the near edge into view; a cell wider than the view lines up on its left edge.
    if (left < 0) root.scrollLeft += left;
    else if (right > root.clientWidth) root.scrollLeft += Math.min(right - root.clientWidth, left);
}

export function stopObserving(id) {
    const stop = watchers.get(id);
    if (stop) {
        stop();
        watchers.delete(id);
    }
}

function rowHeight(root) {
    return root.querySelector(".mod-grid-probe").getBoundingClientRect().height || 32;
}

function measure(probe, coarseQuery) {
    return { height: probe.getBoundingClientRect().height, coarse: coarseQuery.matches };
}
