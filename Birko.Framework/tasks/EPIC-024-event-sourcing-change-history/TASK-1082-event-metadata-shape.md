---
id: TASK-1082
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-12
depends-on: []
blocks: [TASK-1084, TASK-1086, TASK-1088]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The event metadata shape: what an event holds, its operation, its cause

## Context

FEATURE-025 D7: each event says whether it holds a full entity, a diff or a snapshot; an event without the note is
a full entity, so every event written so far still reads correctly. D11: with a cause, the event type is the cause's
name, and the operation (created, updated, deleted) is in metadata; without one, the type stays
`Created`/`Updated`/`Deleted`. `IEvent.Metadata` is a string the wrappers never fill today; the generic event store
already persists it, so no schema change.

Decisions: D7, D11 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] One metadata shape (JSON) with the payload kind (full, diff, snapshot), the operation, and an optional cause (name, recorded parameters, caller context); one reader and one writer for it.
- [ ] An event with null or empty metadata reads as a full entity whose operation is its event type (today's events).
- [ ] Without a cause, event types are unchanged (`Created`/`Updated`/`Deleted`).
- [ ] Round-trips on the in-memory event store and one SQL event store.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
