---
id: TASK-671
parent: STORY-038
feature: FEATURE-016
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P3
assignee: unassigned
created: 2026-10-19
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: []
pr: null
github-issue: null
jira-key: null
---

# `--b-color-primary-alpha-*` is missing while the other four semantic tints have it

> **Moved from WorkoutTracker TASK-125 on 2026-10-19.** It was filed there as Birko.Web work, where the framework's pick never saw it. Every TASK / STORY / FEATURE id in the body below is **WorkoutTracker's** (its TASK-123 is this repo's [[TASK-599]]). There, TASK-125 stays open as the Reps-side check, blocked on this task.


## Context

**Filed 2026-08-02, late.** Recorded on **TASK-100** as *"Note for the framework backlog (not filed)"* and then
not filed. The smallest of the three found by one sweep for this pattern (with TASK-123 and TASK-124), and the
one most likely to be dismissed as trivia — which is roughly why it sat in a paragraph.

### The gap

The `--b-color-*-alpha-{bg,border}` family covers **danger / success / warning / info** but **not primary**.
TASK-100 hit it while building the end-of-absence offer card: with no primary tint available, the card is
**neutral rather than tinted**.

TASK-100 judged that defensible on its own terms, and it is — the four existing tints are already spoken for on
Today (illness, vacation, deload, and the queued-write note), so a neutral offer card does not collide with
them. The point is not that the card is wrong. It is that the *reason* it is neutral is a missing token rather
than a design choice, and nothing on the card says so. The next person to want a primary tint will find the
same gap and make the same local decision.

TASK-100's own note names the shape: *"the gap is the same shape as TASK-113's missing `*-light` tokens"* — and
that one turned out to be hiding a family-wide contrast failure (**TASK-123**). This is not a claim that this
gap hides anything comparable; it is a reason not to leave a known incompleteness in a token family
undocumented.

## Change

Add `--b-color-primary-alpha-bg` and `--b-color-primary-alpha-border`, per theme, matching how the other four
are derived. Then re-examine the offer card — **as a separate judgement**, not automatically.

## Acceptance criteria

- [x] `--b-color-primary-alpha-{bg,border}` exist in **both** themes, derived the same way as the other four
      rather than hand-picked, so the family stays a system.
- [x] The pair meets the same contrast expectation as the rest of the family. **Coordinate with TASK-123** — if
      that task changes how the semantic families derive their values, this one should land in the same shape
      rather than adding a fifth member to a pattern about to be replaced.
- [x] Whether the end-of-absence offer card *should* become tinted is decided explicitly and recorded here.
      Adding the token does not oblige any surface to use it, and Today already carries four tints — a fifth may
      be noise. **Default to leaving the card alone** unless someone argues otherwise.
- [x] Symbio is checked for a local workaround that hand-rolls a primary tint; if one exists, it comes out and
      is the proof this was worth doing.

## Out of scope

- Any other missing token. This is the primary alpha pair only.
- Restyling the offer card as part of landing the token — that is a visual decision with its own owner
  (FEATURE-004 D4), and the card is currently *fine*.

## Human test plan

- [ ] N/A — fully covered by automated tests if the token is added without changing any surface. If the offer
      card is retinted after all, that becomes a visual check on a device and this line should be replaced with
      it rather than ticked.

## Change (2026-12-01)

- **Derived as the family:** each theme's own primary at the family's opacity, 0.08 / 0.3 on light surfaces (light,
  finstat) and 0.15 / 0.4 on dark ones (dark, neon). Plain `rgba()` like the four siblings, so the Avalonia generator
  emits it too. `color-mix()` would have followed the theme by itself, but the AXAML emitter cannot read it. Finstat gets its own
  green pair, because inheriting the light tint would give a blue tint on a green brand. Inverse inherits the page's, as its
  siblings do. TASK-123 / TASK-599 are done and did not change how the family derives, so there was nothing to wait for.
- **Contrast**, body text on the tint composited over the theme's background (the contrast tool measures text pairs,
  not tints), next to the siblings:

  | Theme | primary | danger | success | warning | info |
  |---|---|---|---|---|---|
  | light | 16.05 | 15.82 | 16.38 | 16.39 | 16.22 |
  | dark | 13.49 | 14.14 | 12.69 | 12.42 | 13.03 |
  | neon | 11.62 | 14.33 | 11.62 | 12.83 | 12.20 |
  | finstat | 9.53 | 9.09 | 9.42 | 9.42 | 9.33 |

- **The offer card stays neutral** (the default above; nobody argued otherwise). The token exists, and no surface is
  obliged to use it.
- **Consumers:** Symbio hand-rolls no primary tint (its `rgba(37, 99, 235, …)` hits are focus rings). Presenter has two,
  `color-mix(… --b-color-primary 18%)` in `remote-page.ts` and a fixed blue 0.08 / 0.06 in `slide-styles.ts`: candidates
  for Presenter, not removed here.
- **Found on the way, not fixed:** finstat inherits the light theme's danger / success / warning / info tints, which are
  built from light's colours, not finstat's (finstat danger #f26d4f against the tint's #dc2626). Same shape as the
  primary gap; its own task if wanted.
- Framework: `tokens.json` plus the generated AXAML (`BColorPrimaryAlphaBg` / `Border`, Color and Brush). Birko.Web
  `8be075b` (`task/TASK-671`, cut from `release/v0.5.12` because `tokens.json` already carries TASK-601; merged into it).
  Playground `ac7298d`: device-fix-check § 10, 4 rows, red without it; 309/309 with it. DesignTokens tests 67/67 against
  the release tree; Avalonia tests 448/448.
- **Push order:** the DesignTokens parity test compares `tokens.json` with the BirkoWeb checkout, so the Framework
  commits carrying 601 / 671 go out with Birko.Web v0.5.12 or after it, never before (against Web main they fail 4 rows).


**Signed off by the user and merged, 2026-12-01:** Birko.Web v0.5.12 (`8ae5188`, tag v0.5.12, local), after the release code review.
