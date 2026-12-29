---
id: TASK-1082
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: []
blocks: [TASK-1084, TASK-1086, TASK-1088]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The event metadata shape: what an event holds, its operation, its cause

## Context

FEATURE-025 D7: each event says whether it holds a full entity, a diff or a snapshot; an event without the note is
a full entity, so every event written so far still reads correctly. D11: with a cause, the event type is the cause's
name, and the operation (created, updated, deleted) is in metadata; without one, the type stays
`Created`/`Updated`/`Deleted`. `IEvent.Metadata` is a string the wrappers never fill today; the generic event store
already persists it, so no schema change.

Decisions: D7, D11 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] One metadata shape (JSON) with the payload kind (full, diff, snapshot), the operation, and an optional cause (name, recorded parameters, caller context); one reader and one writer for it.
- [x] An event with null or empty metadata reads as a full entity whose operation is its event type (today's events).
- [x] Without a cause, event types are unchanged (`Created`/`Updated`/`Deleted`).
- [x] Round-trips on the in-memory event store and one SQL event store.

## Outcome (2026-12-29)

**What was built.** `Birko.Data.EventSourcing/Events/EventMetadata.cs`, the one shape of `IEvent.Metadata`, with its one
writer and one reader. No schema change, since every event store already persists the string.
- `EventMetadata { Payload: Full | Diff | Snapshot, Operation?: Created | Updated | Deleted, Cause?: EventCause }`.
- `EventCause { Name, Parameters, Context }`, with text values, so the shape depends on no type.
- `Write` stores fixed JSON: System.Text.Json, camelCase, enums as camelCase text, nulls left out.
  Example: `{"payload":"diff","operation":"updated","cause":{...}}`.
- `Read` reads it and ignores fields it does not know.
- Null, empty or blank metadata (every event written before FEATURE-025) reads as a full entity whose operation is its
  event type (`OperationOf`: Created / Updated / Deleted, else none).

**Judgement calls**
- *A fixed JSON format,* not the wrapper's pluggable `ISerializer`. The metadata is stored: a wrapper switching
  serializers must not make its old events unreadable.
- *Foreign metadata is refused by name* (`FormatException` naming the event). Its payload kind cannot be known, and
  treating it as a full entity would rebuild from the wrong data. Checked first: no consumer authors event metadata;
  DraCode only copies it between events, which stays valid.
- *Wrappers unchanged.* Their events keep null metadata, which reads exactly as before. Writing it belongs to TASK-1084
  (diff mode) and TASK-1086 (cause), where the payload and cause exist. "Without a cause, event types are unchanged" holds
  by construction.

**Tests**
- `Task1082EventMetadataTests`, 10 cases: the exact JSON; null, empty and blank as legacy; unknown fields ignored; five
  foreign shapes refused.
- The shared `EventStoreContract` gains the round trip (a legacy event and a caused diff event on one history). Run on
  the in-memory store (EventSourcing 73/73) and SQLite (EventSourcing.SQL 38/38). The MongoDB, RavenDB, Elasticsearch and
  Cosmos contracts compile it and run it live.
- Split: a lenient reader (foreign → full) failed the 5 refusal cases.

Respec: `store-decorator-composition` gains the requirement and a scenario. Docs: Birko.Data.EventSourcing `CLAUDE.md`;
Recent Updates entry.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
