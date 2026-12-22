---
id: TASK-1113
parent: EPIC-001
feature: FEATURE-015
status: done
priority: P2
assignee: ai
created: 2026-12-22
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# The web focus ring sits 2 px out from the control, so it reads on a filled button

## Context

The user's decision 2026-12-22 (FEATURE-015 D17), refining TASK-983: the ring stays "G" (a 1 px line in the theme's
focus colour plus a tight 4 px glow at 50%, TASK-983's per-theme colours), **set 2 px out from the control**, with the
gap in the page colour. Reason: on a filled control (a primary `b-button`, a checked checkbox, a filled chip) G's line
is the control's own colour, so only the halo shows; TASK-983 measured 3:1 against the page and the secondary surface,
never against a fill. Rendered in all four themes for the decision (the desktop preview, TASK-103).

The desktop gets the same ring in TASK-103; this is the web half. `Birko.DesignTokens/tokens.json` is the one producer
of `--b-focus-ring` (and the inset and danger forms), generated into Birko.Web's CSS.

## Acceptance criteria

- [x] `--b-focus-ring` / `--b-focus-ring-danger` in `tokens.json` become gap + line + glow in every theme, e.g.
      `0 0 0 2px <page bg>, 0 0 0 3px <line>, 0 0 4px 3px <glow 50%>`, keeping TASK-983's line and glow colours.
- [x] Decide the inset forms (TASK-986, used by DraCode's tab bar): a gap inside a control may not fit; measure DraCode's
      case and keep, adapt or record them.
- [x] Measured: the line reaches 3:1 against the page **and** against a filled primary control, in every theme and the
      inverse areas; `focus-ring-check` extended with a filled `b-button`, red before.
- [x] Generated; token-parity CI and DesignTokens tests pass. Birko.Web work in a worktree; one tag.
- [x] CHANGELOG names the visual change: written into Birko.Web's v0.5.27 entry at the push, per its rule (one entry per tag).

## Human test plan

- [x] (passed 2026-12-22, by the user) In the Playground, Tab through buttons (filled and ghost), a checkbox, an input and a table: every stop shows the
      ring, in each theme, and nothing shifts.

## Implementation plan

Not drafted: the criteria name the work; one design choice is recorded in the Outcome (the desktop keeps a gapless token).

## Outcome (2026-12-22)

**Tokens** (`tokens.json`, every theme and the inverse area): `--b-focus-ring` / `-danger` are now
`0 0 0 2px var(--b-bg), 0 0 0 3px <line>, 0 0 4px 3px <glow 50%>`, TASK-983's line and glow colours kept (Finstat's
deeper line and lighter glow too). The gap is `var(--b-bg)`, so a container that sets its own background (an inverse
area) gets its own gap colour. The gapless forms are kept as new **`--b-focus-ring-line` / `-danger-line`**: the desktop
draws its ring 2px out with REAL space for the gap (TASK-103, signed off by the user), so it takes the line form
(`BFocusRingLine`); the gap forms paint in a `var()`, which the AXAML emitter refuses, so they stay CSS-only. The desktop
picture is unchanged (486/486, no screenshot moved).

**Inset forms** (TASK-986, DraCode's tab bar): unchanged. They draw the ring inside a control whose outside is clipped or
crowded; there is no outside for a gap to sit in.

**b-button** had no focus rule at all (the shared `focusVisibleSheet` is adopted by nothing) and showed the browser's
default outline; its inner button now draws `--b-focus-ring` on `:focus-visible`.

**Checks** (Playground `focus-ring-check`, extended): in light, dark, neon, finstat and the inverse area on light and on
finstat, both outer rings have a 2px gap that IS the page colour and a line to 3px at 3:1+ on the page and the secondary
surface; both `-line` forms keep TASK-983's line; a real Tab onto a filled primary `b-button` draws the ring. **54/54**
against the worktree, **24/54 on Birko.Web main** (no gap, no `-line` tokens, `b-button` drawing nothing). Also `verify` 0
failing, `keyboard-check` 266/266, `theme-roundtrip` 11/11, `button-disabled-reason-check` 20/20. DesignTokens 73/73
against the two branches.

**Branches:** Framework `task/TASK-1113` (tokens, emitter comment, the desktop's switch to `BFocusRingLine`, this file) and
Birko.Web `task/TASK-1113` (the generated CSS, `b-button`, the README token row), held so Framework main keeps matching
Birko.Web main (token-parity CI) until both merge; the Playground check is committed with the merge. Birko.Web ships it
with TASK-1099 as **v0.5.27**.
