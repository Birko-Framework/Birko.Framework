---
id: TASK-1078
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-08
depends-on: []
blocks: []
related: [TASK-1047]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A host cannot ask what one task has spent, nor hold a budget per task

## Context

Asked for by DraCode's session (dracode-f7) for DraCode TASK-027, 2026-12-08 (its user decided the design): a Kobold's
reflect sees its task's real spend. DraCode sets `TrackedLlmProvider.TaskId` on each Kobold's provider, so usage records
carry the task.

## Acceptance criteria

- [x] `IUsageRepository.GetTaskSpendAsync(projectId, taskId, ct)`: the summed cost of the records with that ProjectId and
      TaskId, a database aggregate on `StoreUsageRepository` like `GetProjectSpendAsync`; the interface default refuses
      (`NotSupportedException`) as TASK-1047's do.
- [x] `CostTrackingService.GetTaskSpendAsync(projectId, taskId)`: 0 when tracking is off or there is no repository.
- [x] `BudgetConfiguration.TaskBudgetUsd` (default 0 = none), bound from `CostTracking:Budget`; documented as information
      for hosts, not enforced by `CheckBudgetAsync`.
- [x] Tests: two tasks of a project, the same task id in another project, and untasked usage, summed per task (InMemory
      and SQLite); the service's two zero cases; `CheckBudgetAsync` ignores the task budget.

## Done (2026-12-08)

Birko.AI.Resilience.Tests 27/27, Birko.AI.Resilience.Data.Tests 38/38. Without `StoreUsageRepository.GetTaskSpendAsync`
the store test does not compile (the default is not reachable through the class). DraCode told.

## Human test plan

N/A: covered by the store and service tests; DraCode's TASK-027 exercises it in its agents.
