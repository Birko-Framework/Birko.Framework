---
id: TASK-1124
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P1
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-02]
pr: null
github-issue: null
jira-key: null
---

# Agent.AddTool does not apply CommandSandbox: a run_command tool added later runs unsandboxed

## Context

Read from code: `Agent.CommandSandbox` is pushed to every `RunCommandTool` when it is set and on `RebuildTools`, and its doc says it reaches every `RunCommandTool`; but `Agent.AddTool` does not apply it. A `RunCommandTool` added after the sandbox is set runs commands with no sandbox. A confinement that silently does not apply is a security defect.

Spec area: `llm-provider-and-agents`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced: set `CommandSandbox`, `AddTool(new RunCommandTool(...))`, run a command, observe it unsandboxed (or closed with the evidence)
- [ ] If real: every way a `RunCommandTool` joins the agent gets the agent's sandbox, with a regression test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
