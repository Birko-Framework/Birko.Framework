---
id: TASK-1086
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1082, TASK-1084]
blocks: [TASK-1087]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The cause scope, and naming events after it

## Context

FEATURE-025 D8: code opens a named cause around a block of writes (a name, parameters, caller context such as
source register, import batch, filing); every event written inside it carries the cause without the cause being passed
to each save. It flows across awaits and into called methods; the innermost cause wins. D11: with a cause the event type
is the cause's name and the operation goes in metadata (TASK-1082).

Decisions: D8, D11 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] Writes inside a cause scope carry its name, parameters and context; writes outside it are unchanged.
- [x] The cause flows across awaits and parallel work started inside the scope; nested scopes: the innermost wins; leaving a scope restores the outer one.
- [x] With a cause, the event type is the cause's name and metadata holds the operation, on full and diff events alike.
- [x] Works on the sync and async wrappers.

## Outcome (2026-12-29)

**What was built**
- `Events/EventCauseScope`: `Begin(name, parameters, context)` returns an `IDisposable`; `Current` reads the cause. An
  empty name is refused (it becomes the event type).
- The cause lives in an `AsyncLocal`. So it flows across awaits and into tasks started inside the scope, nests with the
  innermost winning, and is restored on dispose (idempotent). Parallel flows keep their own.
- `EventCauseScope.Stamp(event, payload, operation)` is the one place a cause is applied. Inside a cause the event type is
  the cause's name, and the metadata holds the payload kind, the operation and the cause (TASK-1082's shape). Outside
  every scope the event is returned untouched, so events stay byte for byte as before.
- Used at every event-building point of both wrapper bases, sync and async: `NewEvent` (create, full update, delete) and
  `UpdateEvent`'s diff and snapshot branches. Rebuilding reads the operation from the metadata, so a caused delete still
  clears the entity.

**Judgement calls**
- *Parameters and context as text dictionaries,* given by the caller. Which command parameters are "marked for recording"
  (D9's first half) is the CQRS step's job (TASK-1087). The scope records what it is handed.
- *An `AsyncLocal`, not a parameter,* as D8 asks ("no need to pass it to each save").
- *Isolation by design.* A task started outside a scope does not see a scope opened later in another flow (the
  parallel-flows test).

**Tests.** `Task1086CauseScopeTests`, 6 cases:
- caused update and delete events, with the outside create and a later create unchanged; parameters, context and
  operation in metadata; a rebuild sees the caused delete;
- caused diff events, which still rebuild;
- flow across `Task.Yield` and into `Task.Run`; the inner scope wins; dispose restores the outer;
- eight parallel flows keep their own causes;
- the sync wrapper;
- an empty name is refused.

Split:
- a `Stamp` that ignores the cause failed 5 of 6;
- a dispose that does not restore failed the 2 tests that check after a scope.

EventSourcing 97/97, EventSourcing.SQL 39/39, Composition 28/28, EventBus 147/147.

Respec: `store-decorator-composition` gains the requirement and a scenario. Docs: Birko.Data.EventSourcing `CLAUDE.md`;
Recent Updates entry.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
