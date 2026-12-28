---
id: TASK-1028
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P3
assignee: unassigned
created: 2026-11-29
depends-on: [TASK-1027]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Refuse a `[UtcField]` write into a column still `timestamp` on a non-UTC PostgreSQL session

## Context

Split from [[TASK-1027]] (option b of its open decision; the user chose option a for TASK-1027, 2026-11-29). A
`[UtcField]` value is bound as `timestamptz`. Written into a column that is still `timestamp` (the type change from
`PlanRepair` not run yet), PostgreSQL converts it through the session time zone: measured on Europe/Bratislava, 00:30Z
was stored as 01:30, with no error. On a UTC session the stored value is right.

No known deployment needs this today: Symbio's production and staging PostgreSQL run `Etc/UTC` (measured 2026-11-29),
DraCode recreates its test database, and BardStudio is SQLite only. The deployment rule (type change first on a non-UTC
server) is documented in the PostgreSQL README. **Build this when a non-UTC PostgreSQL deployment appears**, or when a
consumer asks for it.

## Proposal

At store initialisation on PostgreSQL, read the stored type of each `[UtcField]` column (the drift check's catalogue
query, rule 63) and the session `TimeZone`. If a column is still `timestamp` and the time zone is not UTC, refuse writes
to that table with an exception naming the column and the `PlanRepair` statement. Reads stay allowed (they are correct).

Cost: one catalogue query per table at initialisation; measure it before deciding whether it is on by default.

**Decided by the user (2026-12-28):** build it now (not deferred until a non-UTC deployment appears).

## Acceptance criteria

- [ ] On a Europe/Bratislava session, a write to a `[UtcField]` column still `timestamp` is refused, naming the column
      and the fix; red without the guard (the shifted row is stored).
- [ ] On a UTC session, and after the type change, the same write succeeds.
- [ ] The initialisation cost is measured and recorded.

## Human test plan

N/A: covered by the live PostgreSQL suite.
