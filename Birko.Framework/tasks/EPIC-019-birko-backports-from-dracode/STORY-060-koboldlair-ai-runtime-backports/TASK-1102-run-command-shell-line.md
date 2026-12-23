---
id: TASK-1102
parent: STORY-060
feature: FEATURE-026
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] An option to run a whole command line through the platform shell (`/bin/sh -c`, `cmd /c`), still under `ICommandSandbox`
- [x] Decide the default with the user; tests on both platforms' shells

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

The user's decision: a new `command_line` parameter. It runs through `cmd.exe /d /s /c "{line}"` on Windows (`/s` keeps
the line literal, `/d` skips AutoRun) and `/bin/sh -c {line}` elsewhere (the line as one argument), and passes through
the `ICommandSandbox` as before. `command` + `arguments` are unchanged; both forms, or neither, are an error and run
nothing (a blank `command` used to throw into the same "Error:" text). TASK-1100's cut-output note now names
`command_line` for redirecting to a file. Merge gate: on Windows `cmd /c` runs only a line's first line and answered
success, so a multi-line `command_line` is refused there (join with `&&`); `/bin/sh` runs every line. Without that
check `A_multi_line_command_line_runs_every_line_or_none` fails on Windows (1 of 1).

Tests: 6 facts in `Task1101To1103FileAndCommandToolsTests` (multi-line, pipe, redirection, exit code, both-or-neither, the request's
shape, the sandbox), green on Windows and on Linux (`dotnet/sdk:10.0` container).
