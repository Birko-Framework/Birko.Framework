---
id: TASK-1102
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

# run_command takes command and arguments apart and runs without a shell

## Context

Found by TASK-1100's review of Birko.AI's default tools (2026-12-18); filed as its own task by the user's decision (a
feature, not a defect). `run_command` takes `command` and `arguments` separately and starts the process with no shell, so pipes, redirection and builtins fail, and small models split a command line wrongly. TASK-1100 points a cut output at "redirect it to a file", which needs a shell. Unblocks: DraCode's Kobolds' build and test commands.

## Acceptance criteria

- [ ] An option to run a whole command line through the platform shell (`/bin/sh -c`, `cmd /c`), still under `ICommandSandbox`
- [ ] Decide the default with the user; tests on both platforms' shells

## Human test plan

N/A — fully covered by automated tests.
