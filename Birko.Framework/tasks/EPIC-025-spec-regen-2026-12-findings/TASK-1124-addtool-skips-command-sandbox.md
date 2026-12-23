---
id: TASK-1124
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Reproduced: set `CommandSandbox`, `AddTool(new RunCommandTool(...))`, run a command, observe it unsandboxed (or closed with the evidence)
- [x] If real: every way a `RunCommandTool` joins the agent gets the agent's sandbox, with a regression test

## Outcome (2026-12-23)

**Reproduced first**, then fixed with the same change for TASK-1124 and TASK-1125. `RunCommandTool` now keeps two
sandboxes: its own (`Sandbox`, from its constructor or set directly) and the agent's (`AgentSandbox`, internal, set only by
the agent). A command runs under `EffectiveSandbox`: the agent's while one is set, else the tool's own. `Agent` writes
only `AgentSandbox`: on `CommandSandbox`'s setter and `RebuildTools` as before, and now also in `AddTool` (TASK-1124). It
never touches a tool's own (TASK-1125). The rule, recorded in `CommandSandbox`'s doc: the host's sandbox, while set,
confines every run tool; with none, each tool keeps its own.

**Proven able to fail:** `Task1124And1125SandboxReachTests` (4) run a real command and read which sandbox prepared it. On
the old code **3 fail**: a tool added after the sandbox ran unconfined; a tool's own sandbox was erased by a rebuild and by
the agent's "none"; and with the agent's set and then cleared, the tool's own was gone. The fourth (a tool added before the
sandbox was set) passes on both: a contract pin. `Task1076CommandSandboxTests` now reads `EffectiveSandbox`, since
`Sandbox` is the tool's own. Birko.AI.Tests 209/209, Birko.AI.Agents.Tests 86/86, Birko.AI.Providers.Tests 324/324.

**DraCode is not exposed today** (checked): `Drake.cs:470` sets a kobold's `CommandSandbox` after the agent is built with
its default tools, so it reaches the run tool; DraCode's `AddTool` calls add only non-command tools, and it builds no
`RunCommandTool` with its own sandbox. DraCode builds against the change unchanged.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
