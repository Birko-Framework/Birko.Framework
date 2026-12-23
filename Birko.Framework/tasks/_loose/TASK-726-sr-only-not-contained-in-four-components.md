---
id: TASK-726
parent: null
feature: null
status: done
priority: P3
assignee: ai
created: 2026-10-22
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# `.sr-only` text in b-kanban, b-qty-stepper, b-rating and b-gallery does not scroll with its container

## Context

Found while fixing TASK-725's follow-up. The ClientApi.CSharp tester reported that `b-json-diff` stretched the
document: its `.sr-only` spans (`position: absolute`) had no positioned ancestor inside the component, so inside
BAppShell's scrolling `main` they extended the window instead. `b-json-diff` and `b-tabs` were fixed with
`:host { position: relative; }`, and Playground `sr-only-contain-smoke` guards them.

The same check, which scrolls a container and requires each `.sr-only` to move with it, **fails** for these four:
`b-kanban`, `b-qty-stepper`, `b-rating` and `b-gallery`. Their hidden text stays put when the container scrolls.
But a 900x600 probe measured **no document growth** for any of them, even with text written into their live regions.
`b-tabs` grew the document with its region empty. Why the two groups differ is not established.

## Acceptance criteria

- [x] Explain why the four did not stretch the document where `b-json-diff` / `b-tabs` did, or find a setup where they do
- [x] Give each a containing block for its `.sr-only`, without moving any other absolutely positioned part of it
      (drag ghost, popovers, zoom overlay), and add each to `sr-only-contain-smoke`

## Outcome (2026-12-22)

**Why the four did not stretch the page (acceptance 1): luck, not containment.** Measured in plain DOM, a 1px
`position: absolute` box 1500px down a scrolling container, Chrome and Firefox:

| Variant | Chrome | Firefox |
|---|---|---|
| the shared `.sr-only` (`margin: -1px`), block or flex position | no growth | no growth |
| no margin (b-tabs' own rule had none) | **grows** | no growth |
| the shared rule, position in a line of text (b-json-diff's span, after the marker) | **grows** | no growth |
| the shared rule without its `clip` | no growth | **grows** |

Chrome counts an out-of-flow box's *margin box* toward the page's overflow, and the shared rule's 1px box with
`margin: -1px` has an empty one; Firefox leaves out a clipped box. All four use the shared rule from a block or flex
position, so neither engine counted them. The real components agree: with `b-tabs` / `b-json-diff` forced back to
`position: static`, the page grew to 1501 / 1562px in a 600px window, and back to 600 with only their `.sr-only`
hidden; the four stayed at 600 at the same depth.

**But the defect was real, and user-visible:** their hidden text did not scroll with the container (moved 0), and
`b-rating`'s hidden elements are its focusable radios. **Tab to a rating out of view in a scrolling container focused
its radio and left the container at scrollTop 0, rating not in view, in Chrome and Firefox** (real keys). Fixed: the
container scrolls to it (Chrome 1167, Firefox 1167).

**The fix (acceptance 2):** `:host { position: relative }` for `b-qty-stepper`, `b-rating` and `b-gallery`. Their other
positioned parts are unaffected: the gallery's zoom button and arrows sit in the already positioned `.stage`, its zoom
is `position: fixed`. **`b-kanban` does not get a positioned host**, deliberately: `_checkStacked` resolves
`stackBelow` through an absolutely positioned probe, documented to take any length incl. %, and a positioned host would
make a % resolve against the board itself ("narrower than 50% of itself" is never true). It gets a positioned wrapper
`.live` round its live region only.

**Pinned:** Playground `sr-only-contain-smoke` gains the four plus one check that bringing a scrolled-away rating's radio
into view scrolls the container to it (through `scrollIntoView`, the scroll focus performs: `focus()` itself is refused
while another smoke on that page has a modal open, which made a first version pass or fail by timing). **8/8 twice;
3/8 twice on main.** Also `verify` 0 failing (incl. TASK-950's `stackBelow` checks), `keyboard-check` 266/266,
`focus-ring-check` 54/54, `a11y-name` 43, `a11y-description`, `ribbon-a11y` 22/22, `webkit-check` and
`cross-engine-check` green.

## Human test plan

- [x] (passed 2026-12-23, by the user: no window scrollbar, Tab scrolled to the rating, announcements read) Each of the four inside a scrolling page container: no second scrollbar, and the screen-reader announcements
      still read (NVDA or Narrator)
