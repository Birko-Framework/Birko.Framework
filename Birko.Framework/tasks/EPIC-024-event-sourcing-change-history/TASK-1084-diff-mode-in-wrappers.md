---
id: TASK-1084
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1081, TASK-1082, TASK-1083]
blocks: [TASK-1085, TASK-1086, TASK-1088]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Diff mode in the event-sourcing store wrappers

## Context

FEATURE-025 D1: each wrapped store chooses what an update event holds, the whole entity (default, today) or a diff.
D3: a single update reads the stored entity first to know the old values, in diff mode only; the filter-based updates
(`Update(filter, Action<T>)` and `Update(filter, PropertyUpdate<T>)`) already read the rows and copy them before
applying the change. D10: an update that changes nothing appends no event and does not move the entity's version; the
entity is still saved. Create events stay full, delete events unchanged. The event is built in one place per wrapper
(`NewEvent`), sync and async, single and bulk.

Decisions: D1, D3, D10 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] A per-store option selects full (default) or diff; with the default every event is byte-for-byte as today (existing tests unchanged).
- [x] In diff mode, single, bulk, filter + Action and filter + PropertyUpdate updates each append a diff event per changed entity, on the sync and async wrappers.
- [x] A single update with no prior row (or a read that finds none) is reported, not turned into a diff against nothing.
- [x] An update with an empty diff appends no event and leaves the entity's version where it was; the store write still happens.
- [x] Concurrent updates of one entity still refuse the second writer of a version (the existing uniqueness), now with diffs.
- [x] Live: the event stores the framework ships (in-memory, SQL and one document store) persist and read diff events.

## Outcome (2026-12-29)

**What was built.** `EventSourcingOptions.Updates`: `UpdatePayload.Full` (the default) or `Diff`.
- Each wrapper base (sync and async) has one producer of update events, `UpdateEvent(before, after, version)`:
  - full mode calls today's `NewEvent`, so events stay byte for byte as before, with no metadata;
  - diff mode computes the `EntityDiff` under the field policy (TASK-1083) and writes it with `diff` / `updated`
    metadata (TASK-1082);
  - it returns no event when the diff is empty.
- All four update paths, on the sync and async wrappers, use it:
  - single and collection updates read each stored entity first (D3);
  - filter + `Action<T>` and filter + `PropertyUpdate<T>` copy each row before changing it in place (D3; they did not
    copy before).
- An empty diff appends no event and does not move the version; the store write still happens (D10).
- A missing stored row in diff mode is refused with `EntityNotFoundException`, before anything is appended.
- Create events stay full; delete events are unchanged.
- The collection update now refuses a store delegate that returns an item with no `Guid`, before any event. This closes a
  null path the new read exposed (CS8629).

**Tests.** `Task1084DiffModeTests`, 7 cases:
- the default is byte for byte as before;
- every async update path appends a diff per changed entity (single, collection, Action, PropertyUpdate; old and new
  values; versions 1–4), and the same on the sync paths;
- no stored row is refused with nothing appended;
- nothing changed gives no event, the version kept, and the store written;
- a stale writer of a version is refused (`EventStoreConcurrencyException`);
- the diffs rebuild the stored state (an ignored field stays at its default).

Live: the shared `EventStoreContract` gains "a diff event round-trips and applies". Results: in-memory 85/85, SQLite
39/39, MongoDB live (replica set) 31/31. Cosmos, Elasticsearch and RavenDB compile it and skip without servers.

Split: with full events forced on the async side, 4 of 7 fail. The other 3 are pins: the default, the concurrency
refusal, and the sync test on the other wrapper.

**Found and fixed: TASK-1083 regression.** `StoreWrapperBuilder` builds the wrapper by reflection, and
`Activator.CreateInstance` does not fill in optional parameters, so the new options argument failed 4 Composition tests.
Corrected in its own commit (`TASK-1083 (correction)`); Composition 28/28. The miss: Composition was built after
TASK-1083, but its tests were not run.

**Also.** Two new contract cases first lacked the contract's `Ready()` gate, so on a provider without a server they failed
instead of skipping (seen on MongoDB standalone); gated. EventBus 147/147.

Respec: `store-decorator-composition` gains the requirement and a scenario. Docs: Birko.Data.EventSourcing `CLAUDE.md`;
Recent Updates entry.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
