---
id: TASK-1087
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1086]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# A Birko.CQRS pipeline step that opens the cause per command

## Context

FEATURE-025 D8: operations sent as commands through Birko.CQRS are named after the command automatically, by a
pipeline step that opens the cause scope (TASK-1086) around the handler. D9: it records only command properties the
consumer marked for recording, so nothing (a password, personal data) is recorded by default.

Decisions: D8, D9 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] A command sent through the pipeline with the step registered writes events named after the command.
- [x] Only properties marked for recording appear in the event's cause parameters; an unmarked property never does.
- [x] Without the step registered, nothing changes.

## Outcome (2026-12-29)

**Placement (the user's decision):** a new bridge project, `Birko.CQRS.EventSourcing`, like `Birko.EventBus.EventSourcing`.
Neither Birko.CQRS nor Birko.Data.EventSourcing gains a dependency; a consumer imports the bridge only when it uses both.

**What was built**
- `CommandCauseBehavior<TRequest, TResult>` (`IPipelineBehavior`). For an `ICommand` / `ICommand<T>` it opens
  `EventCauseScope.Begin(commandType.Name, parameters, context)` (TASK-1086) around the handler:
  - parameters = only the `[RecordInCause]` properties, as invariant text (per-type reflection cached);
  - context = `{ command: full type name }`.
- Queries pass through without a cause.
- `AddCommandCauses()` registers it as an open generic `IPipelineBehavior<,>`, which the mediator resolves per request
  type. Without it, nothing changes.

**Judgement calls**
- *The event is named after the command's type name* (`RenameAccount`), not a humanised form. It is predictable, and
  greppable in the history.
- *Commands only.* A query writes nothing, so a cause around it would only add overhead.

**Tests.** `Task1087CommandCauseTests`, 2 cases, through the real mediator, a real wrapper and an event store:
- a command writes its update named after it, recording exactly AccountId, NewName and Fee (`1.5`, invariant), never
  the unmarked password, with the command's full name in the context;
- without the step the event is `Updated` with no metadata, and a query runs outside any cause.

Split: a step that does not open the scope failed the first test; the second is the "nothing changes" pin.

**Registration:** slnx (CQRS and Tests), workspace, Sandbox aggregator (its own repo, own commit), README, CLAUDE-projects,
`docs/cqrs.md`, spec map (`store-decorator-composition`, with a requirement and a scenario), project CLAUDE.md / README,
generated spec links. The solution and Sandbox build.

Recent Updates entry, with two oldest rolled (the user's approval for these tasks).

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
