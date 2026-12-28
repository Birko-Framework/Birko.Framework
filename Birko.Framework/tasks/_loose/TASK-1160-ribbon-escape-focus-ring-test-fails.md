---
id: TASK-1160
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P2
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-12-28
depends-on: []
blocks: []
findings: [FIELD-1160]
pr: null
github-issue: null
---

# RibbonTests.Escape_inside_a_collapsed_groups_flyout_closes_it fails (CI and locally)

## Context

Observed 2026-12-28: CI `build-and-test` failed on `8fb96d69` and `c5a3b0f9` with
`Birko.Xaml.Avalonia.Tests.RibbonTests.Escape_inside_a_collapsed_groups_flyout_closes_it`:
`Expected chunk.Classes.Contains(":focus-visible") to be True because after Escape the ring shows where focus went`
(TASK-103's keyboard focus ring). It passed on CI for `e917d266` and `721b9b78` earlier the same day.

Measured locally (Windows): it fails **every time**, run alone, at `c5a3b0f9` and also at `e917d266` (a temporary
worktree), so no commit of that day caused it; none of them touched `Birko.Xaml.*`. Avalonia is pinned (12.2.2), so a
floating package is ruled out. Not reproduced as a pass anywhere locally; the CI passes and failures alternate.

Also seen once on `8fb96d69`: `Birko.BackgroundJobs.Tests.Processing.FileJobLockProviderTests.The_os_frees_an_exclusive_handle_when_its_holder_is_killed`
failed (passed on the next run).

## Acceptance criteria

- [ ] Find why `:focus-visible` is missing after Escape (focus restore path, last-input tracking, timing) — measured, not
      assumed (rule 54); fix the control or the test; CI green on the test.
- [ ] Record whether the BackgroundJobs lock test is a separate flake.

## Human test plan

In the Gallery: collapse a ribbon group, open its flyout with the keyboard, press Escape: focus returns to the group's
button with the focus ring visible.
