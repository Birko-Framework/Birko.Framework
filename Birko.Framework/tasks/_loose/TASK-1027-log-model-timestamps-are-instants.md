---
id: TASK-1027
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
created: 2026-11-29
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The log model's CreatedAt / UpdatedAt / PrevUpdatedAt are instants, stored as wall clocks

## Context

From DraCode's report (2026-11-29, session dracode-aa): a UTC `DateTime` written to a SQLite store reads back
`DateTimeKind.Unspecified`, and DraCode's stats call `ToUniversalTime()` on it, shifting it by the machine's offset.
By TASK-256 / TASK-263 (convention rule 29) a plain `DateTime` column is a wall clock and `[UtcField]` declares an
instant. But `AbstractDatabaseLogModel` (Birko.Data.SQL/Models/AbstractLogModel.cs) defaults `CreatedAt` and
`UpdatedAt` to `DateTime.UtcNow`, which makes them instants. They are mapped as wall clocks all the same, so every
consumer's created and updated times read back `Unspecified`. DraCode's `TaskRecord.UpdatedAt` is one of them.

**The user's decision (2026-11-29): mark them `[UtcField]`, measuring first.**

**Measured blast radius** (classes inheriting `AbstractDatabaseLogModel`, transitively):

| Consumer | Tables | Providers |
|---|---|---|
| Symbio | 237 | PostgreSQL in production, SQLite gates |
| DraCode | 13 | SQLite, PostgreSQL |
| BardStudio | 8 | SQLite |
| Presenter, Reps | 0 | — |

Symbio, Reps and Presenter already treat `Unspecified` as UTC at their API boundary (two `UtcDateTime` JSON
converters and a `SpecifyKind`), so their output does not change.

## Measure first

1. On live PostgreSQL, **before** the ALTER: a `[UtcField]` value (bound as `DateTimeOffset`, i.e. `timestamptz`)
   written into an existing `timestamp` column, with the session time zone UTC and non-UTC. Which instant is stored,
   and what reads back? Same on SQL Server (`datetime2` versus `datetimeoffset`) and MySQL.
2. What the drift check reports for the changed column type, and whether `EnsureSchema` changes anything by itself.
3. `DateTime?` (`PrevUpdatedAt`) under `[UtcField]`: allowed and round-trips null.
4. SQLite: old wall-clock rows read correctly as UTC under `[UtcField]` (measured at this report: yes, exact instant).
   A filter whose bound equals an old row's value to the tick misses it, because old and new rows are stored in
   different text formats (`2026-10-31 00:30:00` versus `…+00:00`). Measured: a range starting at the row's own
   instant found 0 rows.

**The SQLite boundary defect is not fixed now (the user, 2026-11-29).** It misfires only for a row written before a
field became `[UtcField]`, compared with a bound equal to it to the tick. DraCode, the one consumer switching a field
today, recreates its throwaway test database. Measurement 4 decides whether this task's old log-model rows need it.

**The default stays (the user chose option 2 over flipping it):** a plain `DateTime` is a wall clock, and an instant
declares `[UtcField]`. Every consumer had patched around the default (Symbio's and Reps' JSON converters, Presenter's
and DraCode's `SpecifyKind`). That is the case for flipping it, recorded here in case it comes back.

## Change (after the measurement)

- Mark the three properties `[UtcField]` in `AbstractDatabaseLogModel`.
- Generate the per-provider ALTERs a consumer needs (PostgreSQL `ALTER COLUMN … TYPE timestamptz USING col AT TIME ZONE
  'UTC'`, and the SQL Server / MySQL equivalents) and hand Symbio and DraCode a script for their pending-DDL ledgers.
- Tell Symbio, DraCode and BardStudio before it ships.

## Acceptance criteria

- [ ] The four measurements above are recorded, live on every provider.
- [ ] The log model's three timestamps read back `DateTimeKind.Utc` on every SQL provider, for new rows and for rows
      written before the change.
- [ ] A write before the consumer has run its ALTER either stores the right instant or is refused, never shifted
      silently.
- [ ] The consumers have their ALTER script and were told.

## Human test plan

N/A at the framework level: covered by the live provider suites. Each consumer verifies its own deploy.
