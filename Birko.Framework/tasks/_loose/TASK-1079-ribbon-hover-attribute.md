---
id: TASK-1079
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-09
depends-on: []
blocks: []
related: [TASK-1077]
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-ribbon: an attribute that says whether hovering a tab reacts

## Context

The user's request (2026-12-09): a property on b-ribbon saying whether it should react to hover. Today entering a tab
with the pointer previews that tab's panel and, on a ribbon that is not pinned and collapsed, opens it after 100 ms.

## Decision (the user's, 2026-12-09)

A multi-value attribute rather than a boolean: `hover`, a space-separated list of `preview` (show the hovered tab's
panel) and `expand` (open a collapsed ribbon that is not pinned). Absent means both, today's behaviour. `none` means
neither. Case and extra spaces are ignored. With `preview` alone a collapsed ribbon is not opened, so nothing is shown
on hover until it is open. Leaving the tabs and panel still closes an unpinned ribbon, as before.

## Acceptance criteria

- [x] `hover` absent: unchanged (preview and expand, pinned and unpinned).
- [x] `none`: no preview, no expand; a click still selects the tab and opens the ribbon.
- [x] `expand`: opens on hover, keeps showing the active tab. `preview`: previews only while open, never opens.
- [x] A guard: Playground `ribbon-hover-check` (12/12 on the change, 7/12 on v0.5.22), in build-and-test's matrix.
- [x] README, CLAUDE.md and CHANGELOG (v0.5.23).
- [x] Signed off by the user.

## Human test plan

In the Playground, on a ribbon with `hover="none"`, then `"expand"`, then `"preview"`: move the pointer across the tabs
with the ribbon collapsed and pinned, and check it reacts as described above; with no `hover`, as before.

## Done (2026-12-09), signed off by the user

Birko.Web `d42c87a` + the version commit, merged and tagged `v0.5.23`; Playground `12b011e`.

## Progress

Built in the Birko.Web worktree `Web.worktrees/TASK-1079` (branch `task/TASK-1079`). tsc clean; ribbon checks on the
change: hover 12/12, large-height, mixed, a11y and category pass.
