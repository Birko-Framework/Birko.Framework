---
id: TASK-1167
parent: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-30
depends-on: []
blocks: []
related: [TASK-827, TASK-828]
findings: [FIELD-CI-2026-12-30]
pr: null
github-issue: null
jira-key: null
---

# RavenDB: a filtered PropertyUpdate on a cold index patches nothing and reports success

## Context

Found in CI on 2026-12-30: the live-tests run for c26d5036 failed in the RavenDB job.
`Task827PatchTests.Sync_parallel_increments_are_not_lost` expected `Hits` 80 and found 79. Reproduced locally on the
RavenDB container: it failed on the first, cold run (1 m 24 s) and passed 5 runs after. The change under test (TASK-190)
does not reach this path.

**Mechanism.**
- `RavenDBStore.Update(filter, PropertyUpdate)` → `TryPatch` finds the documents with a query, `Read(filter, …)`, then
  patches each one by id.
- On a database where no index covers the filter yet, the first query creates RavenDB's automatic index and answers from
  it before it has caught up. It finds no document.
- `TryPatch` then returns `true` with nothing patched (`if (ids.Count == 0) return true;`), so the increment is lost
  silently (rule 22).
- TASK-828's index wait runs after a save and waits for existing indexes. It cannot cover an index the query itself
  creates.

The async path is the same. Every filtered patch, and the portable read-modify-save fallback, reads through the same
query.

## Acceptance criteria

- [ ] A filtered write on RavenDB matches the documents a non-stale read would match: its matching query waits for
      non-stale results (or the auto index is ensured first), sync and async.
- [ ] A test that runs the filtered increment against a fresh database (no index yet) and finds every increment applied,
      red with the old query restored.
- [ ] `Task827PatchTests` stable over repeated cold runs.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests.
