---
id: TASK-1166
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-29
depends-on: [TASK-1165]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Undo the records one cause created and deleted

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

This slice completes undo: a record the cause created is deleted, and one it deleted is recreated from its state before
the delete (rebuilt from its history). A created record changed by others since is a conflict, reported, not deleted.

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] Undoing a cause deletes the records it created and recreates the records it deleted, in reverse order with its updates.
- [x] A created record changed since the cause is not deleted; it is reported as a conflict.
- [x] A recreated record has the state it had before the delete, ignored and masked fields at their default (reported).
- [x] Tests on a cause that creates, updates and deletes.

## Outcome (2026-12-29)

**What was built.** `UndoCause` / `UndoCauseAsync` now undo all of a cause's create, update and delete events. Each record is
processed newest change first.
- **Delete.** The record is recreated from its state just before the delete, through the wrapper's own create: a `Created`
  event at the next version, under the undo cause. Older updates of the cause are then undone on that state. If the record
  exists again, it is a conflict (`Reason`: "deleted by the cause, and present again since") and nothing older is touched.
- **Create.** Reached after the cause's later changes are undone. The record is deleted if it now equals its created state.
  Otherwise someone changed it since: it stays, reported as a conflict ("created by the cause, and changed since").
- **Entity type.** Cause events now record their entity type in metadata (`EventMetadata.Entity`, the full name, written by
  `EventCauseScope.Stamp`; optional, so earlier metadata reads unchanged). A record whose events name another type is
  skipped. Without this, the company wrapper would have "recreated" a deleted note as a company: rebuilding any JSON into
  any type succeeds.
- `UndoResult` gains `Deleted` and `Recreated`; `UndoConflict` gains `Reason` for record-level conflicts (empty `Path`). The
  record passed to `DeleteAsync` is a copy, so the wrapper never writes to an object the inner store returned (rule 27).

**Proof.** `Task1166UndoCreatesDeletesTests`, 7 tests.
- Entity check off: 1 of 7 fails, `Another_stores_deleted_record_is_skipped_not_recreated_as_this_stores`.
- Changed-since check off: 1 of 7 fails, `A_created_record_changed_since_stays_and_is_reported`.
- Recreation skipped: 3 of 7 fail, `A_cause_that_creates_updates_and_deletes_is_undone_whole` (Full and Diff) and
  `A_recreated_record_has_its_masked_fields_at_their_default_and_they_are_reported`.
- Each break leaves the others' tests green; those are pins for that break.
- TASK-1165's skip test was narrowed: its "a create stays" assertion was a pin for scope this task now owns.
- Suites: EventSourcing 123/123, Composition 28/28, EventBus 150/150, CQRS.EventSourcing 3/3, EventSourcing.SQL 40/40;
  solution build green.

**Judgement calls.**
- A created record is compared with its created state after the cause's own later updates are undone. A record the cause
  created and then renamed is deleted cleanly. One someone else renamed afterwards stays.
- Events written before this task carry no entity type. They count as this store's, and a record the store does not hold is
  skipped, never recreated.

EPIC-024 done: 13 of 13 tasks. FEATURE-025's tasks are all done, so it now awaits review and the owner's sign-off.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
