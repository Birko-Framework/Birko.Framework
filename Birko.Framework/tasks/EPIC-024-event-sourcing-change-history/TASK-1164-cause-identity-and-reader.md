---
id: TASK-1164
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] Every cause gets an id and a start time when it opens (or the caller passes an id); both are recorded in event metadata; events written before keep reading.
- [x] A reader returns the events of one cause id, across aggregates, in the order written, on every event store (the shared contract).
- [x] Nested causes keep their own ids; the CQRS step's causes get ids too.
- [x] Tests, including two runs of one cause name told apart.

## Outcome (2026-12-29)

**What was built.**
- `EventCause` gains `Id` and `StartedAt`, both nullable, so metadata written before reads unchanged with neither.
  `EventCauseScope.Begin(name, parameters, context, id, clock)` gives every cause the caller's id or a new one (an empty id
  is refused) and its start time from the clock, the system clock by default. A nested cause has its own id. The CQRS step
  calls `Begin`, so each command is a run of its own with no change there.
- `EventCauseReader.ReadCause` / `ReadCauseAsync`, extension methods taking `(cause)` or `(causeId, startedAt)`, on
  `IEventStore` and `IAsyncEventStore`. They read through the store's own `ReadAllFrom(startedAt - Slack)` and keep the events
  whose cause has that id. Every store answers with no interface change, so no consumer's event store breaks. Order is
  `ReadAllFrom`'s: time, then aggregate and version, so each aggregate's events are in version order. A cause with no id is
  refused by name.
- `Slack` (1 s): MongoDB keeps occurrence times to the millisecond, so an event written in the cause's first instant can be
  stored just before the full-precision start. Other causes' events in that window are filtered out by id.

**Proof.**
- `Task1164CauseIdentityTests` (3) cover the scope.
- The shared contract gains `The_events_of_one_cause_run_are_read_by_its_id_across_aggregates`: a second run of the same
  name, an event outside any cause, and a cause with no id are all left out. It passed on the in-memory store, SQL, MongoDB
  (replica set, live), RavenDB (live) and Elasticsearch (live). Not run locally: CosmosDB and the MongoDB standalone, which CI's
  live-tests run.
- The CQRS test gains `Each_command_is_a_cause_run_of_its_own_that_can_be_read_back`.
- Breaking the reader's filter (any cause) and the scope (no id) fails 2 of 4: `Every_run_gets_its_own_id_...` and the
  in-memory contract case are fix-dependent. Contract pins: `A_caller_can_name_the_id_and_the_clock_...` and
  `Id_and_start_time_are_recorded_...`.
- Suites: EventSourcing 107/107, CQRS.EventSourcing 3/3, EventSourcing.SQL 14/14, RavenDB 13/13, Elasticsearch 13/13,
  MongoDB replica set green.

**Judgement call.** A reader method on the event-store interface was rejected. It would break every event store outside
this repo and need an implementation per backend, while `ReadAllFrom` plus a filter is correct on all of them. Its cost
grows with everything written since the cause started, which is said in the type's documentation. A store-side index can
come later if undo measures slow.

**Also fixed:** the `store-decorator-composition` spec's resolved sources lacked FEATURE-025's 11 files (diffs, metadata,
cause scope, options, the CQRS step). The map already covered them by glob, so `/specs verify` could not see them change.
Added. Respecced: a new requirement, "Each run of a cause has an id, and its events are read back by it".

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
