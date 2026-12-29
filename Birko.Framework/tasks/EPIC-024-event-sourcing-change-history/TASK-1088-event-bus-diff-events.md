---
id: TASK-1088
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] The bridge's behaviour for diff and snapshot events is decided with the owner and recorded in FEATURE-025.
- [x] A subscriber can tell a full event from a diff and read either.
- [x] Existing subscribers of a store in full mode see no change.

## Outcome (2026-12-29)

**Decision (the owner, recorded as FEATURE-025 D14):** the bridge passes each event as stored, with typed readers. It does
not attach the whole entity to a diff. That would cost a history read and a bigger message on every publish; a subscriber
needing the full state rebuilds it.

**What was built.** `DomainEventPublished` (Birko.EventBus.EventSourcing) gains three readers:
- `GetMetadata()`: payload kind, operation, cause. It goes through `EventMetadata`, via a new
  `Read(metadata, eventType, describe)` overload, so there is still one reader. No metadata reads as full, as every
  full-mode event.
- `ReadDiff(serializer?)`: a diff event's `EntityDiff`; refuses a full or snapshot event by name.
- `ReadEntity<T>(serializer?)`: a full or snapshot event's entity; refuses a diff by name.

They are methods, not properties, so the message a distributed bus serializes is unchanged; the test checks its JSON
fields. Subscribers of a store in full mode see no change: same fields, null metadata.

**Tests.** `Task1088BusDiffEventsTests` (in Birko.EventBus.Tests, which now also imports Birko.Data.InMemory for a real
wrapper), 3 cases:
- a full-mode event reads as created/full, `ReadEntity` works, `ReadDiff` is refused, and the JSON gains no field;
- a change-mode rename inside a cause reads as diff/updated/`rename`; `ReadDiff` lists the change; `ReadEntity` is
  refused;
- foreign metadata is refused by name.

Results:
- With `GetMetadata()` always answering "full", all 3 fail.
- EventBus 150/150. EventSourcing 97/97 after the reader overload.

Docs: Birko.EventBus.EventSourcing `CLAUDE.md`. Respec: `event-bus-and-messaging` gains the requirement and a scenario.
FEATURE-025 `decisions.md` gains D14 and a history line. Recent Updates entry.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
