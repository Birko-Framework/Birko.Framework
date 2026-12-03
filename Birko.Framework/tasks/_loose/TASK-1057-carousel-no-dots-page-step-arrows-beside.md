---
id: TASK-1057
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: verify
priority: P1
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-549, TASK-1055]
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-carousel: no-dots, step="page", and arrows beside the viewport, for a band of many cards

## Context

Asked for by the user on 2026-12-03, for FlowerFurStudio's home bands (its FEATURE-004 D27, TASK-264), which take
Birko.Web main until launch. As of `919a0e5` / `dc0f928`, a band of many products had a dot per slide position (noise),
arrows that moved one card at a time, and arrows over the first and last card's edge. Generic, not shop-specific;
every default unchanged.

## Acceptance criteria

- [x] `no-dots` renders no dot navigation; arrows, swipe, keyboard and the live status stay. The library's boolean-off
      convention (`no-copy`, `no-clear`), so `no-dots` rather than `dots="false"` (the request allowed either).
- [x] `step="page"`: the arrows (and so the keyboard, which reaches them as buttons) and autoplay move by the slides in
      view (`--b-carousel-per-view`, floored), ending exactly on the last full view; `step="1"` is today's behaviour.
      With dots shown, a dot is a page.
- [x] Arrows beside the viewport: the owner chose **both** an `arrows="beside"` option and a style hook (2026-12-03).
- [x] Component checklist: shared sheet, tokens, i18n (en, sk, cs), the component table and Recent Updates.
- [ ] Signed off, merged and released; FlowerFurStudio told.

## Human test plan

On a band of 10 cards with `per-view="4"` (Playground, or FlowerFurStudio's home page):
1. `no-dots`: no dot row; › still moves, the band still swipes.
2. `step="page"`: › shows cards 5–8, then 7–10 (the last full view, not a half-empty page) and dims; ‹ goes back four.
   The dots are three pages; after a swipe that stops between, the page it falls in is lit.
3. `arrows="beside"`: the arrows sit outside the band at both ends, covering no card; Tab reaches ‹, the cards, then ›.
4. Without any of them: exactly as before (arrows over the edge cards, a dot per position).

## Outcome (2026-12-03)

- `b-carousel.ts`: `no-dots`; `step="page"` (`stepSize`, `positions`: page starts and the last full view,
  `currentPosition`: the page an index falls in), used by next / prev / autoplay; page dots named by
  `bwc.carousel.goToPage` ("Page n"); a move of several slides announced by `bwc.carousel.statusPage` ("Slides 4 to 6 of
  10"); `arrows="beside"` (flex stage, arrows in reading order around the viewport); arrows as CSS parts `arrow` +
  `prev` / `next`.
- Tests: Playground `carousel-smoke` 61 → 79; the 18 new checks fail 13 times against main. Full `verify.mjs` 0 failing;
  locale-keys, a11y-name, rerender-leak, i18n-gaps, device-fix (340), keyboard (264) pass. Typechecks.
- Birko.Web branch `task/TASK-1057` (`bd21e23`); the Playground test change is committed on merge.
