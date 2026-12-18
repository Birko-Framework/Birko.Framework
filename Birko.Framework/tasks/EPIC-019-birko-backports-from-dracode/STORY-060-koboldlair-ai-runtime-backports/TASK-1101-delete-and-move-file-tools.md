---
id: TASK-1101
parent: STORY-060
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1100]
spawned-from: TASK-1100
pr: null
github-issue: null
jira-key: null
---

# An agent has no tool to delete or move a file

## Context

Found by TASK-1100's review of Birko.AI's default tools (2026-12-18); filed as its own task by the user's decision (a
feature, not a defect). With no `delete_file` / `move_file`, an agent reaches for OS-specific shell commands through `run_command` (`rm`, `del`, `mv`), which small models get wrong per OS and which the workspace path checks (`PathHelper.IsPathSafe`) do not cover. Unblocks: DraCode's Kobolds' file housekeeping (named in its TASK-300 review).

## Acceptance criteria

- [ ] `delete_file` and `move_file` tools under the same workspace and allowed-path checks as `write_file`
- [ ] In the default set; tests for a path outside the workspace refused, a missing source, an existing target

## Human test plan

N/A — fully covered by automated tests.
