---
id: TASK-1166
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-29
depends-on: [TASK-1165]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Undo the records one cause created and deleted

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

This slice completes undo: a record the cause created is deleted, and one it deleted is recreated from its state before
the delete (rebuilt from its history). A created record changed by others since is a conflict, reported, not deleted.

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] Undoing a cause deletes the records it created and recreates the records it deleted, in reverse order with its updates.
- [ ] A created record changed since the cause is not deleted; it is reported as a conflict.
- [ ] A recreated record has the state it had before the delete, ignored and masked fields at their default (reported).
- [ ] Tests on a cause that creates, updates and deletes.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
