---
id: TASK-1084
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] A per-store option selects full (default) or diff; with the default every event is byte-for-byte as today (existing tests unchanged).
- [ ] In diff mode, single, bulk, filter + Action and filter + PropertyUpdate updates each append a diff event per changed entity, on the sync and async wrappers.
- [ ] A single update with no prior row (or a read that finds none) is reported, not turned into a diff against nothing.
- [ ] An update with an empty diff appends no event and leaves the entity's version where it was; the store write still happens.
- [ ] Concurrent updates of one entity still refuse the second writer of a version (the existing uniqueness), now with diffs.
- [ ] Live: the event stores the framework ships (in-memory, SQL and one document store) persist and read diff events.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
