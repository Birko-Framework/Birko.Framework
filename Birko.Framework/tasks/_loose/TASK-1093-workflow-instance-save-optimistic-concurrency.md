---
id: TASK-1093
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-16
depends-on: []
blocks: []
related: [TASK-172]
spawned-from: TASK-172
pr: null
github-issue: null
jira-key: null
---

# Two requests firing one workflow instance both save, and the second overwrites the first

## Context

Spawned from [[TASK-172]] (SH-M419), by the user's decision on 2026-12-16. TASK-172 serialized `FireAsync` between
independent callers on **one `WorkflowInstance` object**. Measured there: `FactoryWorkflowInstanceStore.LoadAsync` builds
a new object on every load, so two requests that each load the same instance, fire and save hold two objects. The lock
never sees them; their race is in the store. `SaveAsync` is a read-then-write upsert with no version check (the spec
says so), so the second save silently overwrites the first one's state and history.

No consumer fires workflows today: Symbio registers the engine and defines none. This is the gap to close before one
does, not a live defect.

## Acceptance criteria

- [ ] Decide the mechanism with the user: a version (or `UpdatedAt`) check on `SaveAsync` that refuses a stale save
      with a typed exception, or another shape
- [ ] A save of an instance loaded before another save of the same instance is refused, not applied, on every backend
      the contract suite runs
- [ ] The workflow spec's "Save is a non-atomic read-then-write upsert" requirement is regenerated

## Human test plan

N/A — fully covered by automated tests: a store contract, asserted on every backend by the store contract suite.
