---
id: TASK-787
parent: EPIC-001
feature: FEATURE-001
status: done
priority: P2
assignee: ai
created: 2026-10-29
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# A reorderable list component — drag and drop, keyboard, and a searchable "pick and order" variant

## Context

Asked by the user on 2026-10-29 while walking Symbio TASK-825 (a ProductGrid block's manual product list). Their words:
"maybe we need a birko.web component for it that it is drag and dropable and needs some visual love".

**Measured:** Birko.Web.Components has no reusable reorderable list. Drag and drop exists only inside specific components
(`b-kanban`, `b-table` rows, `b-gallery`, `b-tabs`, `b-tree-menu`), and none of them is a plain ordered list a form can
use.

So consumers hand-roll ▲▼ buttons. Symbio does it three times in its page editor:
- the page's block list;
- a ProductGrid block's manual product list (search, pick, reorder; TASK-825);
- a Gallery block's image rows (TASK-900).

`b-multi-select` was considered for the pick-and-order case and rejected in Symbio TASK-825. It renders its chips from
its option list, so it loses the author's order and hides a pick during a search.

## Acceptance criteria

- [x] **`b-sortable-list`**, a generic ordered list:
  - each row's content is slotted or rendered by the consumer;
  - reorder by **drag and drop**, with a visible drag handle and a drop indicator;
  - reorder by **keyboard**, for example the handle focused plus arrow keys, or Alt+↑/↓;
  - an optional per-row Remove;
  - it emits one `change` event with the new order (ids), and the consumer owns the data;
  - pointer events, so touch works.
- [x] **Layouts** (asked by the user, 2026-10-29), one attribute, e.g. `layout="list" | "grid"`:
  - `list`: one item per line, full width. The default, for text rows such as blocks and a product list.
  - `grid`: items wrap into tiles, for image-like rows such as Gallery images and product cards. Tile size comes from a
    token or attribute (e.g. `item-min-width`), and the grid reflows to the container's width.
  - Drag and drop works in **two dimensions** in `grid`: the drop indicator shows the target slot between tiles, not
    just above or below.
  - Keyboard moves follow reading order in both layouts: ←/→ move one place in `grid`, and ↑/↓ move one row of tiles
    there.
  - Consider a third, `inline` (chips that wrap, for short labels such as tags). Add it if it costs only CSS; otherwise
    record why not.
  - The same `change` event and order semantics in every layout. The layout is presentation only.
- [x] **Accessibility.** The handle has an accessible name naming the row. A move is announced through a live region,
      e.g. "Moved Shaggy fur to position 1 of 3". Focus stays on the moved row.
- [x] **`b-ordered-picker`** (name to be confirmed), search plus a `b-sortable-list` of what is chosen:
  - the consumer supplies the search: a function returning `{ id, label, meta? }` for a query, server-side as in
    Symbio's `wireSearchableSelect`;
  - picking appends at the end; a duplicate pick gives feedback rather than doing nothing silently;
  - a chosen item's label survives a search that does not return it;
  - optional `max`, with a notice when the list goes past it;
  - its value is the ordered id array, as a form-associated element if STORY-023's pattern allows.
- [x] **Visual polish.** Rows follow the design tokens (`--b-*`): a hover state, a lifted dragging row, a drop gap, an
      empty state, a compact size, and a dark theme.
- [x] Playground pages for both, plus smokes. Assert the order after a drag, after keyboard moves and after a search,
      **in each layout**; in `grid`, include a drag across rows. Mutation-prove the order assertion.
- [x] CHANGELOG entry and package version bump. Docs: the component reference.

## Decisions (2026-10-29, the user, on a clickable preview)

Preview: https://claude.ai/artifact/THgTdfDKxaNjfZn8qHMhEK (version 2 carries all of these).

1. **Keyboard: pick up, move, drop.** Space or Enter on the handle picks the row up; arrows move it (↑/↓ by a row of
   tiles in `grid`); Space drops, Escape puts it back, Tab away drops it where it is. One `change` event, on the drop.
   Chosen over "arrows move at once": screen readers keep the arrow keys in browse mode, and a stray arrow moved a row
   with no undo.
2. **The whole row drags; `handle-only` when rows hold controls.** By default a press anywhere on a row drags it,
   except on its own buttons, links and fields. With `handle-only` only the handle does.
3. **`max` is hard.** At the limit a pick is refused with a notice ("The grid shows 5. Remove one to add another.").
   Only a list that is already over it (the limit lowered after picking) shows the extra rows below a line, with a
   notice; nothing is dropped silently. **A long list scrolls** inside a max height, auto-scrolling while a row is
   dragged near its top or bottom edge, and a keyboard move scrolls the row into view.
4. **The picker keeps its Add button**, the same height as its search input.
5. **`inline` ships** (CSS only).
6. **Name: `b-sortable-picker`**, not `b-ordered-picker`.
7. **Touch (proposed with 2, built, not yet confirmed by the user):** a row drags after a 0.35 s press and hold, so a
   swipe still scrolls the page; the handle drags at once. Human test step 3 is where it gets confirmed or changed.

8. **Where the picker's messages show is the consumer's** (asked by the user after the build, approved 2026-10-29):
   each fires a cancelable `notice` `{ kind, text, item? }`; untaken, `notify="toast"` sends `duplicate` / `max` to the toast,
   else they show under the search. `over` is a state: it stays inline under `notify="toast"`, and fires
   `over-cleared` when it ends. sortable-smoke 60/60; mutation-proven (a taken notice still shown: 58/60;
   `notify` ignored: 58/60).

## Resolution (2026-10-29)

Birko.Web `700dd50` (joins v0.1.22 with TASK-786; not pushed or tagged), Playground `8b5e578`.

- **`b-sortable-list`** (`data/`): the rows are the element's light-DOM children with `data-id` (`data-label` names
  one, else its text). Each child gets a generated `slot` name and a shadow `<li>` (handle, slot, Remove); the list
  moves the children themselves, so their order is always the order. A press on a row's own control never drags.
  `layout` list / grid / inline, `removable`, `numbered`, `handle-only`, `limit`, `max-height` (auto-scroll while
  dragging: its own scroller, else the nearest scrolling ancestor, else the page), `item-min-width`, `size="sm"`.
  `change` `{ order, id, from, to, removed? }`, `remove` cancelable, slot `empty`, `getOrder()`, `setItems()`,
  `highlight()`. `limit` and `layout` re-sync the rows and never re-render (a re-render would drop the focus).
- **`b-sortable-item`** (`data/`): a ready-made row (image, label, meta); a placeholder initial in `grid` when there is
  no image, so tiles keep one shape.
- **`b-sortable-picker`** (`inputs/`, form-associated, one `FormData` entry per id): `setSearch()`, debounced 200 ms,
  stale answers dropped; while a new search is pending, Enter and Add pick nothing from the previous results (found by
  the smoke). The picker stops the list's own `change` / `remove` and emits its own `change` `{ name, value, items }`
  and `reject` `{ item, reason }`. Results in a top-layer popover like `b-select`, so a modal does not clip them.
- **Inline ships** (decision 5): it was CSS only.

**Gate:** Playground `sortable-smoke` 53/53 in Chromium and Firefox. `sortable-drag-check.mjs` 13/13 with a real mouse
and touchscreen: a drag per layout, a grid tile into the row above with the drop bar measured in the gap,
`handle-only`, Escape mid-drag, auto-scroll, hold vs swipe. **Mutation-proven:**

| Planted defect | sortable-smoke | sortable-drag-check |
|---|---|---|
| drop slot off by one | 52/52 | **8/13** |
| grid ↓ moves one place | **48/52** | 13/13 |
| `change` carries the old order | **45/52** | **8/13** |

verify.mjs 0 failing three runs in a row (`sortable-smoke` waits for the modal-opening suites: 39/50 inside verify.mjs
before, 52/52 alone), entry-points 427/427, locale-keys 22/22, keyboard-check 222/222, device-fix 140/140, a11y-name 43.
Screenshots of every layout, the limit line, the picker and the empty state, in light and dark, looked over.

## Out of scope

- Replacing the drag and drop inside `b-kanban`, `b-table`, `b-gallery`, `b-tabs` or `b-tree-menu`.
- Adopting the component in Symbio. Symbio files that on its side (Symbio TASK-1006).

## Human test plan

1. Playground: drag a row to a new position, then move one with the keyboard. The order and the announcement are right.
   - **Passed 2026-11-24:** by the agent at the user's request, in Chrome with real clicks and keys, Playground built from Birko.Web main v0.5.3. A mouse drag moved Short pile plush from 6 to 2 ("moved to position 2 of 6"); Space, Down,
     Down, Space moved Velvet mink from 3 to 5, announced as picked up / position 4 / position 5 / dropped at 5 of 6.
     Seen in passing: a mouse click on a handle does not focus it, so the keyboard move starts from Tab, not a click.
2. Playground ordered picker: search, pick three, reorder, then search for something else. The chosen list keeps its
   labels and order.
   - **Passed 2026-11-24:** by the agent at the user's request, in Chrome with real clicks and keys, Playground built from Birko.Web main v0.5.3. Picked Shaggy fur, Velvet mink and Short pile plush (5 of 5), dragged and moved by keyboard;
     a search for "velvet" left the chosen list's labels and order as they were. A sixth pick at the max was refused
     with a notice. The search keeps its text after a pick (by design: the results stay, marked "In the list").
3. On a touch device or touch emulation, drag still works.
   - **Passed 2026-11-24:** `sortable-drag-check.mjs` (puppeteer's touchscreen, trusted touch) 19/19: a held press then a move
     drags, a quick swipe does not.
4. Switch the Playground list to `grid`: tiles wrap with the container's width, and a tile can be dragged into the
   previous row.
   - **Passed 2026-11-24:** by the agent at the user's request, in Chrome with real clicks and keys, Playground built from Birko.Web main v0.5.3. In grid, the 6 tiles wrap to 3, 2 and 1 rows at 320, 640 and 960 px; Teddy bouclé dragged
     from the second row into the first landed at position 1, announced.

## Human test, round 1 (2026-10-29, the user)

Playground steps passed. Touch (decision 7, step 3): "looks ok" in desktop emulation, which the user found hard to
judge; a check on a real touch device is still open.

## Human test, phone (2026-10-29, the user)

At a 390px phone frame in Chrome: the sortable list in grid (two tiles a row, no sideways scroll) and the picker
(results inside the card, Add as tall as the search) passed.

## Released (2026-10-29)

Shipped in Birko.Web **v0.1.22** (pushed and tagged at the user's word). **Follow-up, open:** the touch hold (decision 7) on a real touch device; adoption in Symbio is Symbio TASK-1006.

**Adopted in Symbio, walk PASS (2026-10-30)**, Symbio TASK-1006 (main 7428df17), reported by the Symbio session: the page editor's block list (b-sortable-list, list), ProductGrid's manual products (b-sortable-picker, max = the grid's limit), Gallery images (grid, removable, handle-only, tiles with four b-inputs). Consumer notes offered for API.md, not yet written: (1) a list whose children the host page also re-renders must sit outside the page's morph (Symbio: a `data-morph="skip"` host it fills itself); (2) in Playwright a row's text is the slotted item's, so read b-sortable-item's label/meta attributes; a drag inside a modal needs the rows scrolled into view first or the press becomes a text selection. Still open: the touch hold on a real device.

## Human test run in Chrome (2026-11-15, by the agent, Birko.Web v0.4.12 in the Playground)

1. PASS: a real mouse drag moved row 1 below row 3; by keyboard (Tab-focused handle, Space, ↑ ↑, Space) a row moved
   5 → 3 with focus kept on its handle. Announcements (via `ariaNotify`): "Velvet mink picked up, position 1 of 6. Arrow
   keys move it, Space drops it, Escape cancels." / "Velvet mink, position 2 of 6." / "Velvet mink dropped at position
   2 of 6."
2. PASS: picker: searched and picked three (each to the end, 5 of 5, the counter red at the limit, results marking
   "In the list, #n"), moved one 5 → 3 by keyboard, searched again: the chosen list kept its labels and order.
3. PASS (emulated touch, not a device): `sortable-drag-check` touch cases, a held press then a move drags, a swipe
   does not.
4. PASS: grid, a real drag of tile 4 into the row above put it first; tiles follow the container's width (6 per row
   at full width, 3 at 420px). The Playground card shows 2 columns only because its stage centres the list.

**Found: a mouse wheel over the list did not scroll the page.** The scroller always had `overscroll-behavior:
contain`, so a real wheel over any row of a list with nothing to scroll moved nothing (measured with puppeteer: page
stuck at 3373 of 4235 over a row, scrolling beside the list). Fixed: containment only while the rows overflow
(`.overflows`, ResizeObserver). `sortable-drag-check` wheel section: 3 FAIL against main, 19/19 fixed; verify.mjs 0
failing; keyboard-check 225/225. Birko.Web branch `task/TASK-787b` 192bae4 (v0.4.13), Playground `task/TASK-787b`
f8424e0 (also fixes the Toast item card, which rendered an empty toast). **Not merged:** held until the Symbio
session's gates finish (it builds the shared trees).

Merged (2026-11-15, after the Symbio session's gates): Birko.Web main, tagged **v0.4.13** locally; Playground main. Not pushed.

## Human test run in Chrome (2026-11-21, by the agent at the user's request, Birko.Web main at v0.4.20)

1. PASS: a real mouse drag moved "Shaggy fur" 1 → 3; by keyboard (focused handle, Space, ↑ ↑, Space) it went back to
   1, and "Velvet mink" 2 → 4 announced (via `ariaNotify`) "picked up, position 2 of 6", "position 3 of 6", "position
   4 of 6", "dropped at position 4 of 6". Escape mid-move put a row back.
2. PASS: picker, real typing: searched and added three (5 of 5), moved the last to the top by keyboard (Home), then
   searched again: the chosen list kept its labels and order. At the limit a sixth pick is refused with "The list holds
   5. Remove one to add Shaggy fur." and a `max` notice event.
3. PASS (emulated touch, not a device): `sortable-drag-check` 19/19, a held press then a move drags, a swipe does not.
4. PASS: `sortable-drag-check`: grid tiles wrap (4 columns), a tile dragged up a row lands before its target, the drop
   bar sits in the gap.

Still open, as before: the touch hold on a real touch device. The task stays at verify for it.

**Signed off** by the user (František Bereň, maintainer) on 2026-11-24 on the agent's run of all four steps that day
(real touch covered by `sortable-drag-check`'s touchscreen): "787 can be closed". The click-on-handle focus finding is
TASK-975.
