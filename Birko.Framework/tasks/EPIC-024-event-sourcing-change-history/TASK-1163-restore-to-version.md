---
id: TASK-1163
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-29
depends-on: []
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Restore a record to an earlier version

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

This slice is the restore half: `RebuildAsync(id, toVersion)` (TASK-1085) already gives the state at a version; restoring
writes that state back as an ordinary update, so the history gains a change and loses nothing.

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] The sync and async wrappers restore a record to version N: its state at N is saved as a new update event (a diff in change mode, full otherwise) under a cause named "restore", whose parameters name the version.
- [ ] Restoring to the current version changes nothing (no event); to a version where the record did not exist, or a deleted record, is refused by name.
- [ ] Ignored and masked fields keep their current values (they cannot be restored) and the result says which were skipped.
- [ ] Tests on full and change-mode streams, the version moving by one.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
