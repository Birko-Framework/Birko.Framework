---
id: TASK-1165
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-29
depends-on: [TASK-1164]
blocks: [TASK-1166]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Undo the updates one cause made, with conflicts reported

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

This slice reverses a cause's updates, newest first: for each, the fields it changed are put back to their old values
(from the diff, or from the states before and after it for a full event). A field whose current value is not the value
the cause wrote was changed again since: it is left alone and reported. The reversal is written under a cause "undo <name>"
with the undone cause's id, so it is itself undoable.

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] Undoing a cause restores every field its updates changed, newest change first, on full and change-mode streams.
- [x] A field changed again since the cause is left as it is and listed in the result as a conflict (record, field, the value the cause wrote, the current value).
- [x] The reversal is recorded under its own cause naming the undone cause's id; ignored and masked fields are reported as not restorable.
- [x] Tests, including a conflict and undoing an undo.

## Outcome (2026-12-29)

**What was built.** `UndoCause` / `UndoCauseAsync(cause)` on both wrappers (the bulk wrappers inherit them), with the pure
`CauseUndoPlanner` doing the work.
- The cause's update events are read by its id (TASK-1164) and grouped by record, the record with the newest change first.
  Within a record they are undone newest version first.
- An update's changes are the diff between the states rebuilt just before and just after it, so full and diff streams are
  handled alike.
- A change is put back (its inverse applied to a copy of the record) unless the record changed at or around the same place
  since. "Since" is the diff from the state just after the update to the record as it stands, or as the previous step left
  it. "Around" means the same path, one inside the other, or the same list item (by key) or plain value. Otherwise the change
  is left as it is and reported as an `UndoConflict` (record, path, value written, value now).
- One update per changed record, written under a cause `undo {name}` whose parameters carry `undoes` (the cause id) and
  `cause` (its name). `UndoResult.UndoCause` returns that cause, so an undo can be undone; tested.
- Ignored and masked fields keep their current values and are listed in `NotRestorable`, as Restore does. Records the store
  does not hold are listed in `Skipped`: another store's type in a shared event store, or deleted since. Creates and deletes
  are left to TASK-1166.

**Proof.** `Task1165UndoUpdatesTests`, 9 tests.
- With conflict detection broken (nothing overlaps), 2 of 9 fail: `A_field_changed_again_since_is_left_alone_and_reported`
  and `List_items_are_put_back_and_an_item_changed_since_is_a_conflict`.
- With the inverse broken (re-applying a change instead of reversing it), 8 of 9 fail. The survivor,
  `A_cause_with_no_id_is_refused`, is a contract pin.
- Suites: EventSourcing 116/116, Composition 28/28, EventBus 150/150, CQRS.EventSourcing 3/3, EventSourcing.SQL 40/40.

**Judgement calls.**
- Conflicts are judged by place, not value. A field changed since and then changed back to the cause's value still differs
  from the state after the update only if it differs now, so equal values are no conflict, which is right. A change of a
  sibling field inside the same nested object is not a conflict, because paths only conflict when one contains the other.
  A whole list replaced since conflicts with any change in it, which is the conservative reading.
- A reorder since conflicts with every item change in that list, because its path contains them. That is stricter than
  needed, but it never puts back something a person moved on from.
- A removed item comes back at the end of the list: its old position is not recorded in a diff.
- Records of other types sharing one event store are reported as skipped, not refused: a cause that writes companies and
  notes is undone by calling each store's wrapper.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
