---
id: TASK-1092
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-14
depends-on: []
blocks: []
related: [TASK-1090]
findings: [FIELD-1092]
pr: null
github-issue: null
jira-key: null
---

# The unchecked b-checkbox and b-radio outline is too faint to see

## Context

Symbio's request (2026-12-14, its session said the user approved it), after TASK-1090 noted it: an unchecked
b-checkbox's 1px outline is `var(--b-border)`, 1.23:1 on a white card and 1.41:1 on a dark one (WCAG 1.4.11 asks
3:1). b-radio has the same outline.

## Decisions (the user's, 2026-12-14)

- From two previewed looks, **A**: the outline is the muted text colour (`--b-text-muted`), the same as the OFF switch's
  outline; no new token.
- The radio gets the same fix.

## Acceptance criteria

- [x] The unchecked checkbox and radio outline is at least 3:1 on a light and a dark card; checked and disabled
      unchanged.
- [x] Previewed and chosen by the user before the change.
- [x] A Playground check measures it in both themes and fails on v0.5.25.
- [x] Signed off by the user.

## Human test plan

On a white and a dark card: unchecked checkboxes and radios are clearly visible; checked ones as before; a disabled
one looks faded.

## Done (2026-12-14), signed off by the user

Birko.Web merge with tag `v0.5.26`; Playground check committed. Symbio told.

## Progress

Birko.Web worktree `Web.worktrees/TASK-1092` (branch `task/TASK-1092`): `b-checkbox` and `b-radio` outline
`--b-text-muted` (5.05:1 light, 6.46:1 dark). Playground `switch-contrast-check` gains four checks (checkbox and radio,
light and dark): 15/15 on the change, the four fail on v0.5.25 (1.23 and 1.41). Device, focus-ring, a11y-name,
keyboard checks and the harness pass.
