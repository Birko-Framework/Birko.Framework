---
id: TASK-1028
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] On a Europe/Bratislava session, a write to a `[UtcField]` column still `timestamp` is refused, naming the column
      and the fix; red without the guard (the shifted row is stored).
- [x] On a UTC session, and after the type change, the same write succeeds.
- [x] The initialisation cost is measured and recorded.

## Outcome (2026-12-28)

**Built (the user's decision).** On PostgreSQL a write through a mapping whose `[UtcField]` column is still `TIMESTAMP`,
on a session whose time zone is not UTC, is refused with an `InvalidOperationException` naming the column(s), the zone
and the repair statement (`UtcInstantColumnSql`, the one `PlanRepair` proposes). Reads stay allowed.

- **Mechanism:** `AbstractConnector.RequireUtcWritable(Table)` on every write entry that knows its mapping (model
  inserts and updates, sync and async; PostgreSQL's four bulk writes), and `RequireUtcWritable(tableName)` on the
  by-name funnels, which checks only when exactly one mapping of that name is loaded. The provider answers through
  `UtcWriteRefusal` (base: never). PostgreSQL reads the stored type from the catalogue (`StoredColumnTypes`, the drift
  check's read, rule 63) and asks the server whether the session zone's offset is 0 in January and in July (so
  `Etc/UCT` passes and `Europe/London`, 0 only in winter, does not), instead of matching zone names.
- **Remembered per mapping, passes only:** applying the repair takes effect without a restart; a second mapping of the
  same table without the `[UtcField]` (TASK-1027's wall-clock model) writes wall clocks and passes. My first version
  merged every mapping of a table name and refused that legitimate write; TASK-1027's live test caught it.
- **Cost (measured live):** the first write to a table pays about 40 ms (47 ms with the check vs 4 ms for the next
  write: one catalogue query and one time-zone query), once per mapping and connector; nothing afterwards.

**Tests:** `Task1028UtcWriteGuardLiveTests`: Europe/Bratislava + `TIMESTAMP` column → refused, nothing written; after the
ALTER → written and read back as the instant; `Etc/UCT` + `TIMESTAMP` → stored unshifted. **Revert-and-split:** with the
PostgreSQL refusal disabled, the refusal test fails (no exception; the shifted row is written); the UTC test passes
either way (a contract pin).

**Not covered (recorded), then narrowed (correction, 2026-12-28, the user asked how this gap was handled):** with two
mappings of one table loaded, a write that reaches only a by-name funnel is not checked, because the funnel cannot tell
which mapping writes. The store's filtered `PropertyUpdate` was such a write although the store holds its own mapping;
it now calls `RequireUtcWritable(table)` first (sync and async bulk stores), pinned by
`A_filtered_update_through_the_UTC_mapping_is_refused_when_a_second_mapping_is_loaded` (fails with the call removed).
Expression updates through the store already enter `Update(Table, …)`, which checks. What remains: a direct connector
`Insert` / `Update` by table name with two mappings loaded (a migration test's shape).

Suites live: PostgreSQL 2957, SQL Server 3010 (two timing tests failed once under load, passed alone), MySQL 2972,
SqLite 3583, Data.SQL 1294, SQL.Views 4122. README (PostgreSQL) and spec schema-index-and-ddl updated.

## Human test plan

N/A: covered by the live PostgreSQL suite.
