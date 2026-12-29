---
id: TASK-1089
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1084, TASK-1085, TASK-1086, TASK-1087]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Documentation: the modes, the cause, and mapping diffs to typed notices

## Context

FEATURE-025 D5: the framework records generic diffs; turning them into a consumer's typed notices (FinStat's 98,
"name changed") is the consumer's rule over the diff. Document the modes, the cause, the filtering and the limits, with
an example of such a rule.

Decisions: D5 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] Birko.Data.EventSourcing README and CLAUDE.md describe full and diff mode, the payload kinds, snapshots, the cause scope and the CQRS step, ignore and mask, and the limits (masked fields cannot be restored).
- [x] An example maps a diff to a typed notice ("the diff contains Name" → "name changed").
- [x] A CLAUDE.md Recent Updates entry; FinStat told.

## Outcome (2026-12-29)

**What was written.** A "Change history: full or diff, cause, filtering (FEATURE-025)" section, the same in the
Birko.Data.EventSourcing README and `docs/event-sourcing.md`, with a summary in the project's CLAUDE.md. It covers:
- full and diff mode, and the payload kinds and how to read them;
- snapshots and rebuilding (`RebuildAsync`, `SnapshotEvery`; `Replay` unchanged);
- the cause scope, and the CQRS step (`AddCommandCauses`, `[RecordInCause]`);
- ignore and mask, and **the limit**: an unrecorded value cannot come back, so a rebuild (and a later undo) has those
  fields at their default;
- the event-bus readers;
- the example of D5: a consumer rule turning a diff into typed notices ("name changed from … to …", "officer appointed",
  "officer's role changed", a masked field "changed").

**The example is tested.** `Task1089NoticeExampleTests` holds it verbatim and runs it against a real wrapper in diff mode.
It asserts the four notices, and none for a create. The docs cannot drift from the API without that test failing.
EventSourcing 98/98.

**FinStat told:** a message to the FinStat session after this commit (the acceptance's last row).

Recent Updates entry. EPIC-024's nine tasks are all done. D13 (undo by cause, restore to a version) stays approved and is
decomposed after this ships, by the owner's decision. `RebuildAsync(id, toVersion)` is its building block.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
