---
id: TASK-1125
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P1
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-03]
pr: null
github-issue: null
jira-key: null
---

# Setting CommandSandbox, or RebuildTools, replaces a run_command tool's own sandbox with the agent's (null by default)

## Context

Read from code: a `RunCommandTool` constructed with its own sandbox (`new RunCommandTool(sandbox)` in an overridden `CreateTools`) has it overwritten by the agent's `CommandSandbox` on set and on `RebuildTools`; the agent's is null by default, so `RebuildTools` silently removes the tool's confinement.

Spec area: `llm-provider-and-agents`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced, or closed with the evidence
- [ ] If real: an explicit per-tool sandbox is never replaced by a null agent sandbox (decide which wins when both are set; record it), with a regression test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
