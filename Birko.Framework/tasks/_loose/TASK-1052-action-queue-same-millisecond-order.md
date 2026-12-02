---
id: TASK-1052
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P1
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-581, TASK-605]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Web.Core `ActionQueue`: writes queued in the same millisecond lost their order

## Context

Found by Birko.Web CI on v0.5.14 (`8f5c1b3`): `sync-retry-smoke` saw `PUT x/2, PUT x/1, PUT y/1` where `x/1` was
queued first. The user chose "file P1 and fix now" (2026-12-02).

`ActionQueue.enqueue` stamped each entry `Date.now()`, and `getAll()` / `getPending()` read the `timestamp` index. Two
writes in the same millisecond tie there, and IndexedDB orders a tie by the primary key, a random UUID. So `SyncManager`
could send a later write to an entity before an earlier one, and the earlier one landed last: the server kept the older
value. This can happen in any app, since two writes from one action often land in the same millisecond.

## Acceptance criteria

- [x] Writes queued one after another read back and are sent in the order queued, even within one millisecond,
      superseding writes included.
- [x] Holds across tabs, and needs no database upgrade: entries already queued keep working.
- [x] A regression check that fails on the old code.
- [x] Merged and released (v0.5.15) after sign-off; Symbio told.

## Human test plan

N/A — covered by the Playground check, which freezes the clock (the condition cannot be produced by hand).

## Outcome (2026-12-02)

- `enqueue` reads the newest queued timestamp (`index('timestamp').openCursor(null, 'prev')`) inside its own read-write
  transaction and stamps the entry `max(Date.now(), newest + 1)`. Read-write transactions on one store run one at a
  time, across tabs too, so timestamps strictly increase in the order writes are queued. Callbacks only, so the
  transaction cannot commit between the stamp, a superseding write's deletes and the add.
- Playground `sync-retry-smoke` § 4: eight writes to one entity with `Date.now` frozen, one of them superseding. On the
  old code it failed in 8 of 8 runs (random order, equal timestamps). With the fix it passed 10 of 10, and the full
  `verify.mjs` passed with 0 failing checks. Birko.Web.Core typechecks.
- Fix `369ae43`, merged as v0.5.15 (`1a6a5e6`, tag v0.5.15) on the user's "push"; Playground check committed with it.
