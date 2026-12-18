---
id: TASK-1097
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1093]
spawned-from: TASK-1093
pr: null
github-issue: null
jira-key: null
---

# A JSON or XML store update that fails to write the file leaves its cache holding the unsaved entity

## Context

Found by the code-review pass at TASK-1093's merge gate. `AbstractAsyncJsonStore.UpdateCoreAsync` (and the XML twin, and
create and delete likely alike) assigns `_items[id] = data` and then `SaveDataAsync`. If the write throws (disk full,
file locked), the in-memory cache keeps the new entity while the file keeps the old one: every later read in the process
sees data that was never persisted. For TASK-1093's version check it means a failed save leaves the cached row one
version ahead, so each retry of the same copy is refused until the process restarts.

## Decision (the user's, 2026-12-18)

**Copies + restore.** Measured: the JSON and XML stores share their cached objects with callers both ways — a read
returns the cached object, a create or update keeps the caller's — and change the cache before writing the file. So a
caller's change to a read result alters the store with no save, the filtered `Update(filter, action)` changes the cached
objects before writing, and a failed write leaves the cache ahead of the file. The fix follows the in-memory store's
SH-M311 (TASK-557): keep and hand out copies, made with the store's own serializer, and put the cache back when a write
fails. Rejected: restore only (the shared references would keep altering the cache without a save).

## Acceptance criteria

- [x] A create, update or delete whose file write fails leaves the cache as it was, on the JSON and XML stores (sync and async)
- [x] Reads hand out copies and creates/updates keep copies, on the JSON and XML stores (sync and async, every variant)
- [x] Regression tests that force the write to fail, and that a changed read result or created object does not alter the store

## Human test plan

N/A — fully covered by automated tests.

## Decisions (continued, 2026-12-18)

- **Every call takes turns** (the user's choice, after review passes kept finding races): the stores were never safe for
  concurrent calls (a plain `Dictionary`), yet the store factory shares one between callers. Rejected: documenting it and
  filing thread-safety separately.

## Outcome

**Copies.** The JSON and XML stores keep and hand out copies (`Snapshot`: the store's serializer, the declared type — a
subclass's own members are dropped, as a reload drops them), as the in-memory store does (SH-M311). The caller's created
entity still gets its Guid. Changing a read or created entity no longer changes the store without `Update`.

**A failed write.** `WriteThrough(Async)` applies the change, writes, and on failure re-reads the files so the cache holds
what they hold (also after a multi-file save that failed partway). The re-read is refused, and the touched entries put
back, when it is empty for a cache that held entities, misses an entity the write did not touch, or (XML) skips a file by
path the previous load read; the XML skip baseline is cleared on every successful save. A refused duplicate changes
nothing and reads nothing. The XML separate-file store resolves the path, claims the key, writes, then updates the cache;
a delete removes the file first. A multi-file save is not atomic across files: it shows what landed.

**Every call takes turns.** The bases' `*Core` methods are sealed wrappers around a per-store gate (`lock`; an async
`SemaphoreSlim` that the turn holding it can re-enter, by a per-turn token); bodies are `*CoreLocked`, which the XML
separate/batch stores override. The filtered update and `UpdateAll` run in one turn (read, act on copies, write) so
concurrent `PropertyUpdate` increments land; a row deleted in between is skipped (SH-M434); an update re-checks in its turn
that the entity is still stored. Not gated: settings, Init, Destroy. Not supported: a callback that starts parallel work
on the same store during its turn.

**Tests.** JSON 24 and XML 19 new facts. Split (the eight production files reverted to HEAD): JSON 22/24 and XML 13/19
fail; the pins (the re-entrant delegate; a partway-failed save; four re-read safety rules; the seam guard) were each shown
to fail with only their own fix undone. `WriteSeamGuardCoverageTests` follows the bodies to `*CoreLocked` (each must still
call `EnsureWritable()` first). All 12 test projects importing the stores green (1,982 tests). Consumer: Symbio's
Affiliate.Import (`JsonBatchBulkStore`) creates and updates explicitly; unaffected beyond one copy per write and read.

**Merge gate, correctness: ten passes**, the last clean. Fixed on the way: multi-file partial saves (re-read, not restore);
XML create claiming a key before its path; the batch loaders' silent skips (counted, then by path, then a baseline cleared
on save); a duplicate refusal re-reading the disk; concurrent writers (gate), then readers (full gate, the user's call);
the update's existence check outside the turn; async re-entrancy (deadlock, then a leaking flag, then per-turn tokens);
lost increments (one turn); an empty read-back from a dropped directory; a stale-store lock-out that was tried and removed
because one corrupt or duplicated file wedged every later write. Rejected as findings: none; documented as limits: a
forked task during a turn shares it; a multi-file save is not atomic.

## Progress log

- 2026-12-18 picked (the user: "continue 1097")
- 2026-12-18 implemented (copies, write-through recovery, per-store gate); ten review passes; 12 dependent suites green; spec backend-store-implementations and the stores' CLAUDE.md updated; two Recent Updates entries rolled
