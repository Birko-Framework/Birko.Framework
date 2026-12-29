---
id: TASK-1085
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1084]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Rebuilding an entity from diff events, with a snapshot every N updates

## Context

FEATURE-025 D2: an entity is rebuilt by applying its diffs in order on top of the latest full state (its create
event or the latest snapshot); in diff mode the wrapper writes a full snapshot event every N updates (default 100,
configurable per store), so rebuilding a long-lived entity reads at most N diffs. The wrappers' rebuild path
(`EventSourcedAggregate.LoadFromEvents` / the read path) does not interpret `EventData` today.

Decisions: D2 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] Rebuilding an entity in diff mode yields the state the store holds, after creates, updates and a mixed stream (full events written before switching to diff).
- [x] A snapshot event is written every N diff updates; rebuilding starts from the latest snapshot.
- [x] Rebuilding to a given version stops there (needed by D13's restore later).
- [x] A stream of full events rebuilds as today.

## Outcome (2026-12-29)

**What was built**
- `Diffs/EntityRebuilder.Rebuild<T>(events, toVersion)`, the one producer of rebuilding. In version order up to
  `toVersion`:
  - a full or snapshot event replaces the state;
  - a diff is applied (`EntityDiffer.Apply`);
  - a delete clears it.
- It starts at the latest full state, so with snapshots it applies fewer than `SnapshotEvery` diffs. The entity's
  `Version` is the last applied event's.
- It returns null when the entity did not exist at that version.
- A stream starting with a diff, a diff with no state before it, or data that is not the entity is refused by name.
- Wrappers: `RebuildAsync(id, toVersion)` / `Rebuild(id, toVersion)`, reading `ReadUpToVersion` when a version is given.
  `Replay` stays the aggregate's own `LoadFromEvents`, so a stream of full events replays as today.
- Snapshots: `EventSourcingOptions.SnapshotEvery` (100 by default, at least 1, refused otherwise). In change mode, an
  update whose new version is a multiple of it is written as a full snapshot (redacted, `snapshot` / `updated` metadata)
  instead of a diff.

**Judgement calls**
- *The snapshot is the update's own event*, not an extra event, so every write is still exactly one event.
- *Chosen by version number,* not by counting diffs since the last full event. No history read is needed on the write
  path, and the bound holds for mixed streams too (creates and earlier full events only shorten it).
- *Reads all events up to the version, then applies from the latest full state.* The event stores have no index by
  payload kind. "Reads at most N diffs" (D2) holds for what is applied; reading fewer would need a snapshot index, which
  is not needed yet.

**Tests.** `Task1085RebuildTests`, 6 cases:
- a change-mode stream rebuilds to the stored state, version 4;
- a mixed stream (full, full, diff, diff) rebuilds;
- snapshots land at versions 3 and 6 with N = 3, and the events from version 6 alone rebuild the same state;
  `SnapshotEvery = 0` is refused;
- a rebuild to each of versions 1–5 matches the state recorded after that write;
- a full stream rebuilds; a delete gives null, a rebuild before it gives the entity; no events give null;
- a stream starting with a diff is refused.

Split:
- skipping diff application failed 4 of 6;
- writing no snapshots failed the snapshot test.

EventSourcing 91/91, EventSourcing.SQL 39/39, Composition 28/28, EventBus 147/147.

Respec: `store-decorator-composition` gains the requirement and a scenario. Docs: Birko.Data.EventSourcing `CLAUDE.md`;
Recent Updates entry.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
