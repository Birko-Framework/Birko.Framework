---
id: TASK-1113
parent: EPIC-001
feature: FEATURE-015
status: todo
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

- [ ] `--b-focus-ring` / `--b-focus-ring-danger` in `tokens.json` become gap + line + glow in every theme, e.g.
      `0 0 0 2px <page bg>, 0 0 0 3px <line>, 0 0 4px 3px <glow 50%>`, keeping TASK-983's line and glow colours.
- [ ] Decide the inset forms (TASK-986, used by DraCode's tab bar): a gap inside a control may not fit; measure DraCode's
      case and keep, adapt or record them.
- [ ] Measured: the line reaches 3:1 against the page **and** against a filled primary control, in every theme and the
      inverse areas; `focus-ring-check` extended with a filled `b-button`, red before.
- [ ] Generated; token-parity CI and DesignTokens tests pass. Birko.Web work in a worktree; one tag.
- [ ] CHANGELOG names the visual change.

## Human test plan

- [ ] In the Playground, Tab through buttons (filled and ghost), a checkbox, an input and a table: every stop shows the
      ring, in each theme, and nothing shifts.

## Implementation plan

_Populated by `/tasks plan TASK-1113` — leave empty until then._
