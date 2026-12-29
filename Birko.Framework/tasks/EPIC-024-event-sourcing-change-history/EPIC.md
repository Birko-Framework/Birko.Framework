---
id: EPIC-024
# status — one of: planned, in-progress, done, cancelled
status: in-progress
created: 2026-12-12
owner: ai
affects: [Birko.Data.EventSourcing, Birko.CQRS, Birko.EventBus.EventSourcing]
feature: FEATURE-025
---

# Event sourcing: change history and cause

## Area of concern

`Birko.Data.EventSourcing` wraps a store so every write also appends an event. Today an update event holds the whole
serialized entity, typed only `Updated`, and its `Metadata` is never filled. FEATURE-025 (decided by the owner
2026-12-12, for FinStat's monitoring) adds a per-store change ("diff") mode with a deep, identity-matched diff, a
marker saying what each event holds, rebuilding from diffs with periodic snapshots, a named cause recorded on the
events (a scope, and a Birko.CQRS pipeline step), and per-entity filtering of what reaches the events. No consumer
calls the wrappers today (Symbio and DraCode import the project only), and every addition is opt-in.

## Success criteria

- A store in diff mode appends, per real change, an event holding only the changed fields with old and new values,
  nested parts by path and list items by identity; an update that changes nothing appends nothing.
- Every event says whether it holds a full entity, a diff or a snapshot; events written before read as full.
- An entity in diff mode rebuilds from its events to the state the store holds.
- Writes inside a named cause carry it (event type = cause name, operation and marked parameters in metadata).
- A field can be left out of every event or recorded as changed without its values.

## Tasks

| Task | Decision | What |
|---|---|---|
| TASK-1081 | D6, D4 | The diff engine (compute and apply) |
| TASK-1082 | D7, D11 | The event metadata shape: payload kind, operation, cause |
| TASK-1083 | D9 | Ignore and mask on entity fields, per entity and per store |
| TASK-1084 | D1, D3, D10 | Diff mode in the store wrappers |
| TASK-1085 | D2 | Rebuilding from diffs, with a snapshot every N updates |
| TASK-1086 | D8, D11 | The cause scope, and naming the event after it |
| TASK-1087 | D8, D9 | A Birko.CQRS pipeline step that opens the cause per command |
| TASK-1088 | D1, D7 | What the event-bus bridge publishes for a diff event |
| TASK-1089 | D5 | Documentation: modes, cause, and mapping diffs to typed notices |
| TASK-1163 | D13 | Restore a record to an earlier version |
| TASK-1164 | D13 | A cause carries an id, and the events of one cause can be read (prefactor of undo) |
| TASK-1165 | D13 | Undo the updates one cause made, with conflicts reported |
| TASK-1166 | D13 | Undo the records one cause created and deleted |

D13 (undo by cause, restore to a version) was decomposed on 2026-12-29, after D1–D11 shipped (the owner's decision): TASK-1163..1166.
