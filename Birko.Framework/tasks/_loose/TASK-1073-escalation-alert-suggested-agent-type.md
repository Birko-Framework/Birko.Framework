---
id: TASK-1073
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-07
depends-on: []
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# An escalation for the wrong agent type cannot say which agent type the worker suggests

## Context

Asked for by DraCode's session (dracode-f7) for DraCode TASK-258, forwarded by birko-framework-0b on 2026-12-07 at the
user's request. DraCode reassigns a task whose worker escalated `WrongAgentType`; the worker's reflect call names the
agent type it thinks should take the task, and that suggestion must travel on the alert. Alerts are stored inside a
persisted plan (`ImplementationPlan.Escalations`) and on parked decisions, so a field on a DraCode subclass would be lost
on reload.

## Acceptance criteria

- [x] `public string? SuggestedAgentType { get; set; }` on `EscalationAlert`, documented: for `WrongAgentType`, the agent
      type the worker suggests should take the task; null otherwise or when it named none.
- [x] It survives a JSON round trip inside a plan's `Escalations`; null by default, so a plan stored before it still
      reads (a stored plan without the field reads it as null).
- [x] Tests (`ImplementationPlanTests`, 2 new; 44/44), the Orchestration CLAUDE.md and Recent Updates.

## Human test plan

N/A: a stored field, covered by the round-trip tests; DraCode's TASK-258 exercises the reassignment.

## Done (2026-12-07), signed off by the user

Pushed with the next framework push; dracode-f7 told the commit (27a02538).
