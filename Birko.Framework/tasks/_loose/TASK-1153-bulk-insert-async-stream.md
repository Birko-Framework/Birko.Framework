---
id: TASK-1153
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

# Bulk insert accepts an async stream of rows

## Context

Asked by the FinStat session (its TASK-003, an import of up to 100,000 records), filed by the user's choice (2026-12-24). `PostgreSQLConnector.BulkInsertAsync(Type, IEnumerable<object>, ct)` takes an `IEnumerable`, so rows read asynchronously cannot feed it without buffering; FinStat drives Npgsql's binary COPY from an `IAsyncEnumerable` itself.

## Acceptance criteria

- [ ] The SQL bulk insert accepts `IAsyncEnumerable<T>` on every provider that has a bulk path, streaming rather than buffering
- [ ] Tests, live PostgreSQL included

## Human test plan

N/A — fully covered by automated tests (live PostgreSQL included).
