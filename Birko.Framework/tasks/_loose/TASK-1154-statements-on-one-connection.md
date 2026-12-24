---
id: TASK-1154
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Run several written statements on one connection inside one transaction

## Context

Asked by the FinStat session (its TASK-003), filed by the user's choice (2026-12-24). `DoCommandWithTransactionAsync` runs one command per call; statements that must share one connection (a temporary table lives on it) and one transaction have no public entry point short of a unit of work, so FinStat opens its own connection from `CreateConnection(settings)`.

## Acceptance criteria

- [ ] A public way to run several statements on one connection in one transaction, or inside an open `SqlUnitOfWork`, without the consumer creating its own connection
- [ ] Rules 6 and 7 (boundary width, schema-ensure participation) respected; tests, live PostgreSQL included

## Human test plan

N/A — fully covered by automated tests (live PostgreSQL included).
