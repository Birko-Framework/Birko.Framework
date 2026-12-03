---
id: TASK-1055
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P1
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-550]
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-gallery: arrows on the thumbnail strip, and a zoom moved by dragging instead of scrollbars

## Context

Asked for by the user on 2026-12-03 ("we need this first", ahead of TASK-1025's sign-off), for FlowerFurStudio's product
page (its FEATURE-004 D27, TASK-265), which takes Birko.Web main until launch. As of `1a6a5e6`:

1. The thumbnail strip (`.thumbs`, `overflow-x: auto; scrollbar-width: thin`) showed the browser's scrollbar under the
   thumbnails.
2. The zoom dialog's `.zoom-pane` (`overflow: auto`) showed scrollbars around a magnified photo.

Generic behaviour, not shop-specific.

## Acceptance criteria

- [x] The strip's scrollbar is hidden; ‹ › round buttons at its two ends, styled from the shared `.round-btn`
      (`slideNavSheet`, no duplicated CSS). Placement: **beside** the strip, so no thumbnail is covered (the user's
      choice over overlaying the carousel's `.arrow`, 2026-12-03).
- [x] A click scrolls about the strip's visible width, smooth unless `prefers-reduced-motion`; a button is disabled at
      its end; no buttons when every thumbnail fits. Swipe, trackpad and keyboard scrolling keep working.
- [x] Labels through `label()`: `bwc.gallery.previousPhotos` / `nextPhotos` ("Previous photos" / "Next photos"), in
      every locale bundle (en, sk, cs); overridable by `label-previous-photos` / `label-next-photos`.
- [x] The zoom pane hides its scrollbars. A mouse drags a magnified photo (pointer events, `grab` / `grabbing`, no text
      selection); a click without movement still toggles the magnification; touch pans as before; the arrow keys move it
      while the pane has focus.
- [x] Component checklist: tokens, shared sheet, i18n, the component table and Recent Updates in
      Birko.Web.Components/CLAUDE.md.
- [x] Signed off (the owner, 2026-12-03), merged and released as v0.5.16; FlowerFurStudio told.

## Human test plan

On the Playground's gallery (or FlowerFurStudio's product page) with a mouse:
1. A gallery with more thumbnails than fit: no scrollbar under the strip; ‹ is dimmed, › is not. Click ›: the strip
   moves about a width, smoothly; the main photo does not change. Click until the end: › dims.
2. Narrow or widen the window until every thumbnail fits: both buttons disappear.
3. Open the zoom (⤢), click the photo: it magnifies, with no scrollbars. Drag it with the mouse: it follows, the cursor
   is a closed hand while dragging, nothing gets selected, and releasing does not un-magnify it. A plain click fits it
   again.
4. With the keyboard: Tab to the photo in the zoom, Enter magnifies, the arrow keys move it, Enter fits it.
5. On a phone: the strip still swipes; in the zoom, a magnified photo pans with a finger.

## Outcome (2026-12-03)

- **Strip:** `.thumbs-row` holds `‹ [strip] ›`; the strip hides its scrollbar (`scrollbar-width: none`,
  `::-webkit-scrollbar`). `syncStrip` shows the buttons only while the thumbnails overflow and disables each at its end,
  read in scroll-start terms so a right-to-left page is right too; it runs on render, on the strip's scroll and on
  resize. `scrollStrip` moves by the visible width less one thumbnail (the last one partly seen stays in sight), never
  less than half the width.
- **Zoom:** the pane is still a scroll container (so touch pans natively) with hidden scrollbars, focusable and named
  (`bwc.gallery.zoomPane`, which says Enter magnifies and the arrow keys move it). `bindPanning`: a mouse press that
  moves more than 4px drags (pointer capture, `.dragging` for `grabbing` and no selection) and swallows the click that
  ends it; arrow keys scroll by a tenth of the pane; Enter / Space toggle the magnification around the centre. That
  keyboard toggle was not asked for: without it a keyboard could not magnify, so the arrow keys would have had nothing to
  move.
- **Tests:** Playground `gallery-smoke` 44 → 68 (strip buttons, fit, ends, scrolling, labels, placement; zoom scrollbars,
  pane name, a click vs a drag, cursor, no selection, arrow keys, Enter / Space); `device-fix-check` 3 new checks with a
  real mouse (strip button, click to magnify, drag 60x40px exactly), 313 / 313. Full `verify.mjs` 0 failing;
  locale-keys, a11y-name, rerender-leak, keyboard, i18n-gaps all pass. Birko.Web.Components typechecks.
- **Human test (2026-12-03), run by the agent in the user's Chrome at the user's request, real mouse and keys:** steps
  1, 3 and 4 passed (the strip, the zoom, the keyboard), and it found two defects the headless smoke had missed, each
  fixed red first (`7385aa4`):
  - the strip's buttons measured the fit on the strip they narrow, so once shown they stayed when every thumbnail fit
    the row; narrowed to dots, the first dot was clipped out of reach. Now measured on the row, and the dot row uses
    `safe center`. Checks: thumbnails that fit the row but not the row less the buttons; an overflowing dot row's first dot.
  - the arrow keys scrolled smoothly, so the next key cancelled the last: a quick `→ ↓` moved only down. Now an instant
    step per key; checked by reading the position at once (headless does not animate a smooth scroll, so a wait hid it).
  - One apparent defect was not one: a click on `›` once showed the main photo change, but the event log showed focus on
    a button the agent had not clicked (someone else was using the tab); repeated real clicks never changed the photo.
  - Step 5 (touch) cannot be done by hand in that tool, so `device-fix-check` drives real touch on an emulated phone:
    a finger swipes the strip, and a sideways finger pans the magnified zoom (a mostly vertical swipe moved nothing, the
    same on main: on a tall phone the photo has no vertical room and Chrome locks a touch scroll to its main axis).
- Final: `gallery-smoke` 70 / 70, `device-fix-check` 315 / 315 (real mouse and touch), full `verify.mjs` 0 failing.
- Birko.Web branch `task/TASK-1055` (`a700ab9`, `7385aa4`); the Playground changes (tests, ten photos in its gallery
  demo so the strip overflows) are committed on merge.
