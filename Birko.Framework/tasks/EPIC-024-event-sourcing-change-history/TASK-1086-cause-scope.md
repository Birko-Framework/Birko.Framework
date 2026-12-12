---
id: TASK-1086
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Writes inside a cause scope carry its name, parameters and context; writes outside it are unchanged.
- [ ] The cause flows across awaits and parallel work started inside the scope; nested scopes: the innermost wins; leaving a scope restores the outer one.
- [ ] With a cause, the event type is the cause's name and metadata holds the operation, on full and diff events alike.
- [ ] Works on the sync and async wrappers.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
