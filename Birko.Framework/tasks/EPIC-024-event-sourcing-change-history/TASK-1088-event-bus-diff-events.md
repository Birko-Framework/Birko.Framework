---
id: TASK-1088
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1082, TASK-1084]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# What the event-bus bridge publishes for a diff event

## Context

FEATURE-025's open note: `Birko.EventBus.EventSourcing` publishes each appended event to the event bus, and its
subscribers have so far always received a full entity. With diff mode they can receive a diff. Decide with the owner
whether the bridge passes the event as it is (with its payload kind) or offers subscribers the entity state too, then
build it.

Decisions: D1, D7 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] The bridge's behaviour for diff and snapshot events is decided with the owner and recorded in FEATURE-025.
- [ ] A subscriber can tell a full event from a diff and read either.
- [ ] Existing subscribers of a store in full mode see no change.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
