---
id: TASK-1165
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-29
depends-on: [TASK-1164]
blocks: [TASK-1166]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Undo the updates one cause made, with conflicts reported

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

This slice reverses a cause's updates, newest first: for each, the fields it changed are put back to their old values
(from the diff, or from the states before and after it for a full event). A field whose current value is not the value
the cause wrote was changed again since: it is left alone and reported. The reversal is written under a cause "undo <name>"
with the undone cause's id, so it is itself undoable.

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] Undoing a cause restores every field its updates changed, newest change first, on full and change-mode streams.
- [ ] A field changed again since the cause is left as it is and listed in the result as a conflict (record, field, the value the cause wrote, the current value).
- [ ] The reversal is recorded under its own cause naming the undone cause's id; ignored and masked fields are reported as not restorable.
- [ ] Tests, including a conflict and undoing an undo.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
