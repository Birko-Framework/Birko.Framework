---
id: TASK-601
parent: STORY-038
feature: FEATURE-016
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
created: 2026-10-14
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: [FIELD-039]
pr: null
github-issue: null
jira-key: null
---

# The framework's touch-target token is defeated by the framework's own reset

> **Moved from WorkoutTracker TASK-147 on 2026-10-14.** It was filed there as Birko.Web work, where the framework's pick never saw it. Every TASK / STORY / FEATURE id in the body below is **WorkoutTracker's**. There, TASK-147 stays open as the Reps-side check, blocked on this task.


## Context

**Measured 2026-08-03 while checking a TASK-134 acceptance criterion** that claimed a 44px touch target. It was
false, and fixing it locally exposed why it is false everywhere.

`tokens.css` declares the touch size in rem, with its intent in the comment:

```css
--b-control-min-height-sm: 1.75rem;  /* 28px — dense grids, toolbars */
--b-control-min-height:    2.375rem; /* 38px — default */
--b-control-min-height-lg: 2.75rem;  /* 44px — touch targets */
```

Those px annotations assume a **16px root**. `reset.css` — the same stylesheet consumers are told to adopt
alongside the tokens — then sets:

```css
html { font-size: var(--b-text-base); }   /* 0.875rem → 14px */
```

So in any app that adopts both, the root is 14px and `2.75rem` resolves to **38.5px**, not 44px. The token
documented as "touch targets" lands 5.5px under the platform floor, and the intent recorded in its own comment is
silently wrong.

**Measured in Reps at 320×568:**

| Control | Height | |
|---|---|---|
| Hand-rolled `.side` button (before TASK-134) | **37px** | no min-height at all |
| Same, with `--b-control-min-height-lg` | **38.5px** | the token, resolving against a 14px root |
| Framework `b-button` (the rest row) | **38.9px** | every button in every consumer |
| Today's week-row `Change` (TASK-138, 2026-08-07) | **38.9px** | the same defect, re-measured on a new control — see the note below |

The third row is the one that matters: **adopting the catalogue does not fix this.** TASK-134 assumed it would —
"the b-buttons alongside were already compliant" — and that was wrong, caught only because the assertion measured
all three buttons rather than the one that had been fixed.

Reps floored its own hand-rolled row with `max(var(--b-control-min-height-lg, 2.75rem), 44px)` as a local stopgap,
which is exactly the kind of per-consumer patch that belongs upstream instead.

### Re-confirmed 2026-08-07 while building TASK-138 — and it changed how that task tests

TASK-138 added a `Change` action to Today's week row. It shipped first as `size="sm"` and measured **36.5px**;
dropping the small variant took it to **38.9px** — this defect exactly, on a control written months after it
was filed. Two things worth carrying back here:

- **The screenshot was no help.** The stakeholder preview for that control renders perfectly well at 36.5px;
  only the measurement said otherwise. That is the second time this has happened after TASK-149, which is the
  argument for measuring every new interactive control rather than the ones that look suspicious.
- **The new lane invariant (family G) asserts a *relative* floor, not 44.** It requires the control to be no
  smaller than an ordinary `b-button` on the same surface, because forking a local padding override to reach 44
  on one button is what the catalogue rule forbids — and it would make that control diverge from every other
  button the moment this task lands. So the absolute floor stays this task's to assert, and family G's guard
  rises with it automatically instead of needing a rewrite. Anything that fixes the token here should re-run
  family G and consider tightening it to `assertTouchFloor`.

## Why this is not merely cosmetic

44px is the iOS Human Interface floor and WCAG 2.1 SC **2.5.5** Target Size (Enhanced), at level AAA — *not* SC
2.5.8 Target Size (Minimum), which is 24 × 24 at AA and which this line cited until 2026-08-04 (the same slip was in
TASK-149 and in the component; see that task's corrections note). The 44 is the right target to hold this library to;
the citation overstated what conformance requires. Under it, taps land off-target — and
this app's most-tapped controls are used mid-set, one-handed, while holding a weight. It is also the sibling of
TASK-123 (every semantic tint below the AA contrast floor): a token whose documented intent is not what it
computes, in the shared library, so it is every consumer's defect at once.

## Change

Decide **where** the floor belongs — this carries an open decision, because the two options have different blast
radii:

1. **Make the token absolute** — `--b-control-min-height-lg: 44px` (and reconsider the other two). Honest and
   immediate; loses the rem-scaling that lets the whole control set grow with a user's font size, which is a real
   accessibility property, not decoration.
2. **Make it root-independent** — `max(2.75rem, 44px)`, keeping the scaling while guaranteeing the floor. Slightly
   more subtle; preserves both properties. **Recommended.**
3. **Stop the reset shrinking the root** — set the base size on `body` rather than `html`, so `rem` keeps meaning
   16px. The cleanest in principle and by far the widest blast radius: every rem in every consumer changes size.
   Almost certainly not now, but it is the underlying mistake and should be recorded as such.

Whichever lands, the px comments in `tokens.css` need to become true or go — a comment asserting "44px" beside a
value that computes to 38.5 is what let this survive.

## Decision (the user, 2026-11-29)

- **Option 2:** `--b-control-min-height-lg: max(2.75rem, 44px)`. The tokens stay rem; the 44px is only a floor, so the
  value still grows with a larger root. `-sm` and the default keep their values and get true comments.
- **`b-button` is TASK-139's.** It is not sized from these tokens (its height is padding: 31.9px default, 33.1px lg on
  every pointer, measured), so this token cannot move it. Whether it floors itself under a coarse pointer is the open
  policy-versus-knob decision in TASK-139; Reps raises it today with `--b-button-padding-y`.

## Measured before the change (Playground, 14px root, 2026-11-29)

| | sm | default | lg |
|---|---|---|---|
| token | 24.5px | 33.25px | **38.5px** |
| b-input, fine / coarse | 24.5 / 26.5 | 33.25 / 37 | 42 / 44 |
| b-select | 24.5 / 28.5 | 34 / 39 | 44 / 46 |
| b-tag-input | 30 / 33 | 42.25 / 42.25 | 58 / 61 |
| b-qty-stepper | 24.5 / 26.5 | 33.25 / 44 | 42 / 44 |
| b-button | 22.5 | 31.9 | 33.1 (any pointer) |

With the floor: fine-pointer lg b-input and b-qty-stepper 42 → 44, b-tag-input 58 → 60, b-select stays 44. No consumer
uses a token-sized control at `size="lg"` (searched 2026-11-29). Phone floors already existed per component as
`max(token, 44px)`.

## Acceptance criteria

- [x] The controls sized from these tokens measure **≥ 44px** at `-lg` with a 14px root (device-fix-check § 9: lg
      input and stepper 44 / 44 on a fine pointer; on main 42 / 42). `b-button` is re-scoped to TASK-139 (above).
- [x] The `sm` / default variants reviewed and their comments made true (24.5px / 33.25px).
- [x] Nothing grows on desktop where it should not: `-sm` and the default compute exactly as before (§ 9 asserts
      24.5 / 33.25).
- [x] The px annotations in `tokens.css` state what the values compute to under the shipped reset.
- [ ] Reps drops its local `max(...)` floor on `.side` (Reps' TASK-147; Reps told).
- [ ] The WebKit-lane guard on Reps' hand-rolled controls (Reps' TASK-147). The framework-side guard is
      device-fix-check § 9, red on main.
- [x] Checked against the Playground (full run on the branch) and Symbio: Symbio owns its base tokens, and its
      parity guard compares names only, so nothing moves there until it copies the value (Symbio told).

## Change (2026-11-29)

- `Birko.DesignTokens/tokens.json`: the `-lg` value and the three comments, plus the paragraph above them;
  `tokens.css` regenerated (Birko.Web `771a0ae` on `task/TASK-601`). The theme CSS is unchanged.
- `AxamlEmitter.TryLengthToPx` resolves `max()` of rem/px lengths to its largest part (at the XAML 16px root, 44).
  Without it the generator dropped `BControlMinHeightLg`, which the Avalonia inputs, tag input, colour picker, data
  grid and ribbon fields read. The generated AXAML is byte-identical to before. Tests: 4 `max()` cases and 4 refusals;
  the 4 resolving cases fail with the emitter change stashed. DesignTokens tests 67/67; `verify` reports all 5 CSS and
  6 AXAML files matching.
- Stale "38.5px" notes in Birko.Web.Components CLAUDE.md and `b-segmented`, and README's "= 38px", updated.
- Playground `device-fix-check` § 9 (`9bd5ff3`): the token is 44px at the 14px root and 55px at 20px, `-sm` / default unchanged,
  lg input and stepper reach 44px; two rows red on main (38.5px; 42 / 42).

## Human test plan

- [x] (passed in Reps, its TASK-147, all three ticked there) On the iPhone, tap each of the session's rest controls repeatedly at the edges of the buttons — no missed
      taps.
- [x] (passed in Reps, its TASK-147, all three ticked there) The same row at 320px (Display Zoom, or the WebKit lane's viewport) — still 44px, still not wrapping.
- [x] (passed in Reps, its TASK-147, all three ticked there) One dense surface (Settings' per-exercise rows) to confirm nothing grew that should not have.

## Regression (2026-11-29)

Full Playground run on the branch build: every verify.mjs smoke passes (backport-smoke 505/505); every standalone check
passes except `cross-engine-check` (the same 8 Firefox XML-parse page errors main has) and one keyboard-check row that
passed 254/254 on three reruns.

## Reps (2026-12-01, against release/v0.5.12)

Headless 253/253 on Chromium and WebKit-mobile. Reps dropped its `.side` `max()` (now `min-height:
var(--b-control-min-height-lg)`) and added a WebKit-lane guard (the three session side buttons at least 44px on both
axes). That guard fails on Birko.Web main (38.5px) and passes on v0.5.12. The iPhone pass is still to come. Reps'
TASK-147 criterion "b-button at least 44" stays open with TASK-139.

**Signed off by the user and merged, 2026-12-01:** Birko.Web v0.5.12 (`8ae5188`, tag v0.5.12, local), after the release code review and the user's iPhone pass on Reps (installed app).
