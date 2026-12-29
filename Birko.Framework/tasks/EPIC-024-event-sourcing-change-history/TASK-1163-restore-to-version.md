---
id: TASK-1163
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-29
depends-on: []
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Restore a record to an earlier version

## Context

FEATURE-025 D13 (the owner, 2026-12-12; decomposed 2026-12-29, after D1–D11 shipped as EPIC-024's first nine tasks): undo
reverses everything one cause did, newest change first, putting old values back, deleting what it created and recreating
what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its
own cause. Also: restore a record to an earlier version. A reversal is a new change, never an edit of history. Fields left
out of events or masked (D9, TASK-1083) cannot be restored.

This slice is the restore half: `RebuildAsync(id, toVersion)` (TASK-1085) already gives the state at a version; restoring
writes that state back as an ordinary update, so the history gains a change and loses nothing.

Decisions: D13 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] The sync and async wrappers restore a record to version N: its state at N is saved as a new update event (a diff in change mode, full otherwise) under a cause named "restore", whose parameters name the version.
- [x] Restoring to the current version changes nothing (no event); to a version where the record did not exist, or a deleted record, is refused by name.
- [x] Ignored and masked fields keep their current values (they cannot be restored) and the result says which were skipped.
- [x] Tests on full and change-mode streams, the version moving by one.

## Outcome (2026-12-29)

**What was built.** `Restore` / `RestoreAsync(id, toVersion)` on both event-sourcing wrappers.
- They rebuild the record's state at that version (`Rebuild`, TASK-1085) and write it as an ordinary update inside an
  `EventCauseScope` named `restore`, whose parameters carry the version. History gains one event (full or diff, by the
  store's mode) and loses none; the version moves by one.
- Ignored and masked fields (D9) were never recorded. `EventFieldPolicy.CopyFields` carries their current values onto the
  restored state where that is unambiguous: on the record or in a nested object. Inside a list they stay at their default.
  `RestoreResult.NotRestored` names every ignored and masked path.
- No change: the record already has that state (compared with the diff engine, policy applied), so nothing is written and
  `Changed` is false, even in full mode.
- Refused by name: a record not in the store (`EntityNotFoundException`, so a deleted record), and a version at which it did
  not exist (`InvalidOperationException`, "did not exist at version N").

**Proof.** `Task1163RestoreTests`, 5 tests. Breaking the restore (dropping the field carry-over and the cause name) fails
2 of 5: `A_record_is_restored_as_a_new_change_under_a_restore_cause` (Full and Diff) are fix-dependent. Contract pins, not
evidence: `Restoring_to_the_current_state_writes_nothing`, `A_version_before_the_record_existed_or_a_deleted_record_is_refused`,
`The_sync_wrapper_restores_too`. Suites: EventSourcing 103/103, Composition 28/28, EventBus 150/150,
CQRS.EventSourcing 2/2.

**Judgement calls.**
- A deleted record is refused, not recreated. Recreating it is undoing a delete, which TASK-1166 owns with its conflict rule.
- `NotRestored` lists every ignored and masked path, not only those that differ. A masked value's old value is unknown, so
  whether it "differs" cannot be told; listing all is the claim that holds.

Respecced `store-decorator-composition` (new requirement "A record is restored to an earlier version as a new change"). Docs:
the change-history section (README, docs/event-sourcing.md), project CLAUDE.md, Recent Updates.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
