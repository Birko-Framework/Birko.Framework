---
id: TASK-1164
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-29
depends-on: []
blocks: [TASK-1165]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# A cause carries an id, and the events of one cause can be read

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

Prefactor of undo: a cause is only a name today, and the same name repeats (every day's "RPO import"), so undo cannot say
which run to reverse. Give each cause an id and its start time when it opens, record both in the metadata, and read back
every event one cause wrote across aggregates (the event stores read all events from a time; filter by the cause's id).

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] Every cause gets an id and a start time when it opens (or the caller passes an id); both are recorded in event metadata; events written before keep reading.
- [ ] A reader returns the events of one cause id, across aggregates, in the order written, on every event store (the shared contract).
- [ ] Nested causes keep their own ids; the CQRS step's causes get ids too.
- [ ] Tests, including two runs of one cause name told apart.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
