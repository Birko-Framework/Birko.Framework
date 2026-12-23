---
id: TASK-605
parent: STORY-038
feature: FEATURE-016
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
created: 2026-10-14
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: [FIELD-043]
pr: null
github-issue: null
jira-key: null
---

# `ActionQueue` cannot supersede a queued write atomically, so a collapse can always miss one in flight

> **Moved from WorkoutTracker TASK-173 on 2026-10-14.** It was filed there as Birko.Web work, where the framework's pick never saw it. Every TASK / STORY / FEATURE id in the body below is **WorkoutTracker's**. There, TASK-173 stays open as the Reps-side check, blocked on this task.


## Context

Spawned out of **TASK-172**, which fixed the half that was losing data and hit the wall this task names.

`setWeekOffset` is the app's only *superseding* write (D13): re-picking a week must replace the queued intent,
never stack on it. Reps expresses that as two separate `ActionQueue` calls — read `getPending()`, then
`remove(id)` — around an `api.post` that does the enqueue. TASK-172 established that **which side of the post
the removal runs on changes which failure you get**, and that no ordering available to a *caller* avoids all of
them:

| ordering | offline | online |
|---|---|---|
| remove-then-post | **loses the change** — a window holds neither write (`min = 0`, 3/3 in both engines); a reload or tab eviction in it is silent data loss | fine |
| enqueue-then-remove | fine — outbox is monotonic | **resurrects the stale write** — `SyncManager.sync()` snapshots `getPending()` and *then* stamps `status:'syncing'` via `ActionQueue.update()`, which is a `put`; a `remove()` landing in between is undone by that re-insert, and the abandoned week replays |

TASK-172 ships the ordering picked per-path off `navigator.onLine` as a **hint**, which is sound because both
wrong answers degrade to a pre-existing window rather than a new one. But it is a mitigation, not a fix.

## What it still cannot reach

**A row already `syncing` is invisible to `getPending()`**, so in *either* order the collapse cannot see a
write that is mid-flight. The user re-picks, the in-flight write lands after their new one, and the plan sits on
a week they abandoned — the same last-write-wins exposure D13 recorded and accepted. Nothing in Reps can close
this, because the read and the delete are two transactions with the queue's own state machine moving between
them.

## Change

Give `ActionQueue` a supersede-on-enqueue primitive that performs **delete-matching + insert in one
`readwrite` transaction** on `actions`, so no interleaving is observable — and decide what it does about a
matching row already `syncing` (cancel-on-response, or refuse and let the caller collapse after the drain;
the choice is the substance of this task, not a detail).

Then thread it through `ApiClient` so a queueable write can declare what it supersedes, the way `pinned(...)`
declares `idPinned` today — a `supersedes` key on the meta, evaluated at enqueue time.

Framework-side, so it lands in `Birko.Web.Core` with its frontend tests in `Birko.Web.Playground`'s
`backport-smoke.ts` (the TASK-094 pattern — there is no in-framework JS unit runner). Reps then drops the
`navigator.onLine` branch in `setWeekOffset` and passes the declaration instead.

## Acceptance criteria

- [x] `ActionQueue` can supersede-and-enqueue in one transaction; no interleaving leaves the outbox holding
      neither the old intent nor the new one, and no `update()` `put` can resurrect a superseded row
- [x] The `syncing` case is decided **and written down**, not left to whichever branch happens to run
- [x] Declared through `ApiClient` meta rather than by callers reaching into the queue
- [ ] *(Reps TASK-173)* `setWeekOffset` uses it and the `navigator.onLine` ordering branch is deleted
- [x] Covered in the Playground (its own `sync-supersede-smoke` suite, the newer pattern of `sync-interrupt-smoke`;
      `backport-smoke`'s fake queue updated) — *(Reps TASK-173)* TASK-172's in-page sampler guard still passes in both lanes
- [x] Red-verified: the resurrection case fails before the change

## Out of scope

- The offline empty-window itself — fixed in TASK-172.
- The broader multi-device last-write-wins question, which is D13's accepted exposure and becomes real only
  with multi-user (STORY-007).

## Human test plan

- [x] On the phone, in real airplane mode: re-pick the week, reconnect, and immediately re-pick again while the
      sync chip is still draining. The plan must land on the last week chosen, never on the abandoned one.

## Implementation plan

Decisions (the user, 2026-11-29):
- **A matching row already `syncing` is dropped**, and its write goes ahead after it: the request in flight cannot be
  recalled and may land, but its outcome is ignored (no retry, no dead, no conflict), so the latest pick lands last.
  Refusing while in flight was rejected: every caller would need a retry path for a reason the user cannot see.
- **A superseding write always goes through the outbox**, online too, so it is ordered after one in flight and there
  is never a moment holding neither. Sending directly when nothing is in flight was rejected: while that send runs the
  outbox holds neither, which is the first criterion.

1. `ActionMetadata.supersedes` / `ActionMeta.supersedes`. A match is the same `moduleId` and the same entity
   (`entityType` + `entityId`, else `path`), in any status.
2. `ActionQueue.enqueue`: delete the matches and add in one `readwrite` transaction, issued from request callbacks.
3. `ActionQueue.updateIfPresent`: read and put in one transaction. `SyncManager` uses it for every write back after a
   read (the `syncing` stamp, conflict, `_fail`, `_recover`, `retry`, `_makeFailedDue`).
4. `SyncManager`: a superseded row's outcome neither holds its entity nor notifies; the drain loops until nothing new is
   due; a `sync()` asked for during a drain runs after it; a superseding enqueue starts a sync when online.
5. `ApiClient._sendWrite`: a superseding write is queued, never fetched; without `onQueueAction` it throws.

## Evidence (2026-11-29)

Birko.Web `task/TASK-605` @ `1faeb3b` (worktree `C:\Source\Birko\Web-TASK-605`), v0.5.11 in its CHANGELOG, as
TASK-602's is: both wait for sign-off, and are merged and tagged as **one** v0.5.11 (one tag per push), their two
CHANGELOG entries joined. Playground `33a1279` adds `sync-supersede-smoke`.

- **`sync-supersede-smoke` 27/27** on the worktree:
  - a concurrent sampler sees neither write in 0 of 21 samples over 10 supersedes, and only the latest is left;
  - another plan's and another module's writes stay;
  - a replaced write in flight that answers 500, 409 or 400 leaves the outbox at once, is not brought back, is reported
    to nobody, and the new pick is sent after it;
  - one that lands is followed by the last pick only;
  - dead, backing-off and conflicted rows are replaced, and none holds the new one;
  - online it is sent with no `sync()` call;
  - `ApiClient` queues it without a fetch, still fetches an ordinary write, and refuses without `onQueueAction`.
- **Red:** on main 4 of 27 pass (the declaration does not exist).
  - With the write back made unconditional again (the resurrection), exactly the 7 resurrection rows fail
    (outbox `1,2`, a conflict and a death reported).
  - With delete and add as two transactions, only the sampler fails: neither write in 62 of 83 samples.
- **Regression:** sync-interrupt 25, sync-retry 55 (3 runs each, clean); backport-smoke clean alone (its fake queue gains
  `updateIfPresent` / `onEnqueue`, plus a check that `dispose()` drops the subscription); Core `tsc` clean.
  - The full `verify.mjs` fails on this machine on main as well: 13 kanban, 18 sortable and 5 tree-sort focus and
    keyboard rows, plus modal-focus, bulk-bar, toast-modal, carousel and gallery, in 2 of 2 main runs. The worktree
    showed the same set or fewer.
  - The three sync suites passed in every full run.
- **Left to Reps TASK-173:** `setWeekOffset` passes `{ ...planWeekMeta(planGuid), supersedes: true }` and drops
  `queuedWeekOffsetIds` and the `navigator.onLine` branch; TASK-172's sampler guard in both lanes; the human test plan
  on the phone.

## Reps run (2026-11-29)

Reps branch task/TASK-173 @ `3442bb9`, built against `1faeb3b`.

- **Done there:** `setWeekOffset` passes `supersedes: true`; `queuedWeekOffsetIds`, both remove loops and the
  `navigator.onLine` branch are gone. Acceptance criterion 4 is met on that branch.
- **Found there:** online, the superseding write is queued too, and every Reps caller re-reads Today at once, which raced
  the send. Reps now subscribes to `onSyncComplete` before the post and awaits the next drain when `res.queued`
  (10 s timeout). Recorded in the Core README on `80000b0`.
- **Tests:**
  - A new week-realign case: an offline pick starts sending and is held, the week is re-picked online, the first send is
    released. The server ends on the last pick, outbox empty. Red before the change in both lanes: offset 4, the
    abandoned week, instead of 2.
  - TASK-172's sampler guard and the other week specs 22/22 in both lanes; the full Reps suite 254/254. Criterion 5 is
    met on that branch.
- **Android (Mi A2 Lite):** passed on a dead network, not true airplane mode. Airplane mode does not cut `adb reverse`,
  and `onLine` stayed true. A failed queued pick was replaced by a re-pick at the reconnect, and the server ended on the
  last week.
- **Done since:** the human test plan's real airplane-mode run, below.

## iPhone airplane-mode run (2026-11-29), run by the user

iPhone 13 mini, Safari, over the tailnet (`tailscale serve`), Reps task/TASK-173 built against `1faeb3b`.

- The plan started on week 9. In airplane mode the user picked week 5, then week 3. The sync chip showed one unsynced
  change, so the second pick replaced the first in the outbox.
- With airplane mode off, the user picked week 11 at once.
- The server ended on offset 10 (week 11) and was still there 10 s later. Nothing older landed after it.
- The human test plan is complete. Every acceptance criterion is met; 4 and 5 on Reps' branch task/TASK-173, which
  merges after the tag.
- **Signed off by the user, 2026-11-29.** Held for one v0.5.11 tag with TASK-602, TASK-782, TASK-974 and TASK-954 (the
  user's choice: all five together); it closes at that merge.

**Merged 2026-11-29:** Birko.Web `1cfaa11`, tag v0.5.11 (local, not pushed).

## Closed 2026-12-01

verify → done, the user's call: every Human test plan step passed and Birko.Web v0.5.11 is merged. The unticked criteria are the consumer half, owned by Reps TASK-173.
