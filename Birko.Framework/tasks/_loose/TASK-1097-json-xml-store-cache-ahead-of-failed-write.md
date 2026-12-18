---
id: TASK-1097
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1093]
spawned-from: TASK-1093
pr: null
github-issue: null
jira-key: null
---

# A JSON or XML store update that fails to write the file leaves its cache holding the unsaved entity

## Context

Found by the code-review pass at TASK-1093's merge gate. `AbstractAsyncJsonStore.UpdateCoreAsync` (and the XML twin, and
create and delete likely alike) assigns `_items[id] = data` and then `SaveDataAsync`. If the write throws (disk full,
file locked), the in-memory cache keeps the new entity while the file keeps the old one: every later read in the process
sees data that was never persisted. For TASK-1093's version check it means a failed save leaves the cached row one
version ahead, so each retry of the same copy is refused until the process restarts.

## Acceptance criteria

- [ ] A create, update or delete whose file write fails leaves the cache as it was, on the JSON and XML stores (sync and async)
- [ ] Regression tests that force the write to fail

## Human test plan

N/A — fully covered by automated tests.
