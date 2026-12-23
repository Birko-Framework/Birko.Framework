---
id: TASK-1115
parent: null
feature: null
status: done
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
findings: [FIELD-1115]
---

# b-gallery and b-carousel: pressing an arrow onto the first or last image drops focus to the page

## Context

Reported by the user on 2026-12-23 while checking TASK-726 with Narrator: swapping gallery images with the arrow
buttons, the screen reader read the page title again, "when entered last or first photo". Measured in Chrome and
Firefox, by keyboard (Enter on the focused arrow) and by mouse: the press that reaches the last image sets the
**Next image** button `disabled` (the first image: **Previous image**), a browser drops focus from a button that
becomes disabled, focus lands on `<body>`, and the screen reader starts again from the document. Every further Enter
then does nothing. `b-gallery` sets `disabled` on its main and zoom arrows (`syncArrows`) and its thumbnail strip's ‹ ›
(`syncStrip`); `b-carousel` does the same without `loop`.

## Acceptance criteria

- [x] The press that reaches the first or last image leaves focus on the arrow pressed, in `b-gallery` (main, zoom and
      strip arrows) and `b-carousel` (no `loop`).
- [x] An arrow at its end looks as it does today (dimmed), does nothing when pressed, and says so to a screen reader
      (`aria-disabled="true"`: "unavailable").
- [x] A Playground check presses through to each end by keyboard and by mouse, in Chrome and Firefox, and requires focus
      to stay on the arrow.

## Outcome (2026-12-23)

An arrow at its end is now **`aria-disabled="true"`, never `disabled`**: it keeps focus, a screen reader reads it as
unavailable, it looks as before (the slideNav sheet dims `[aria-disabled="true"]` as it dims `:disabled`, and drops the
hover), and its click handler does nothing (the handlers already clamped; the guard also stops b-carousel restarting its
autoplay timer on a press that changed nothing). One producer: `setAtEnd` / `atEnd` in `slide-track.ts`, used by
`b-gallery` (main and zoom arrows, `syncControls`; the strip's ‹ ›, `syncStrip`) and `b-carousel` (`syncControls`,
no `loop`). The strip's buttons are still `hidden` when every thumbnail fits: that hides them before anyone can be on
them, so it drops no focus.

**Pinned:** Playground `slide-arrow-focus-check` (new), Chrome and Firefox, real Enter and real clicks, pressing through
to each end and once past it, for the gallery's main arrows, its 14-photo strip's ‹ › and a carousel: focus stays on the
arrow, and at its end it is aria-disabled and not disabled. **26/26; 2/26 on main** (only the strip preconditions: on
main focus fell to `<body>` at the end every time). `carousel-smoke` (83/83) and `gallery-smoke` (70/70) now assert the
end state as aria-disabled. Also `verify` 0 failing (one rerun: the first crashed on a 30 s page-load timeout before any
check ran), `keyboard-check` 266/266, `focus-ring-check` 54/54, `a11y-name` 43, `webkit-check`, `cross-engine-check`
green. Docs: Components CLAUDE.md § b-gallery's strip.

## Human test plan

- [x] (passed 2026-12-23, by the user, with Narrator: at the last photo the button is read as unavailable, the current photo is announced, the page title is not read again) With Narrator: Tab to the gallery's Next image, press Enter until the last photo. Focus stays on the button, it
      is read as unavailable, and the page title is not read again. Then Previous image to the first photo.
