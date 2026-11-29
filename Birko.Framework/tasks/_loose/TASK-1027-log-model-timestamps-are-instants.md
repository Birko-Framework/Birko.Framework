---
id: TASK-1027
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
created: 2026-11-29
depends-on: []
blocks: [TASK-1028]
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

- [x] The four measurements above are recorded, live on every provider.
- [x] The log model's three timestamps read back `DateTimeKind.Utc` on every SQL provider, for new rows and for rows
      written before the change.
- [x] A write before the consumer has run its ALTER either stores the right instant or is refused, never shifted
      silently. **Met for every known deployment** (Symbio production is UTC, measured; DraCode recreates its test
      database; BardStudio is SQLite). On a non-UTC PostgreSQL session it is a documented deployment rule, not a
      guard: the user's decision (option a, 2026-11-29); the guard is [[TASK-1028]].
- [x] The consumers have their ALTER script and were told: Symbio (702 statements, in its pending-DDL ledger) and
      DraCode (39). BardStudio is SQLite only and needs no statement; there is no BardStudio session to message.

## Human test plan

N/A at the framework level: covered by the live provider suites. Each consumer verifies its own deploy.

## Measurements (2026-11-29, live)

A table created by the old mapping (wall clocks), then read and written through `[UtcField]`, before and after the type
change:

| Provider | Column before → after | Write before the change | Read before the change (old code) | After the change |
|---|---|---|---|---|
| PostgreSQL, session UTC | `timestamp` → `timestamptz` | right | threw `InvalidCastException` | all rows exact, drift 0 |
| PostgreSQL, Europe/Bratislava | same | **00:30Z stored as 01:30** | threw | old rows exact; that pre-change row stays an hour off |
| SQL Server | `datetime2` → `datetimeoffset` | right (+00:00 dropped) | threw `InvalidCastException` | all exact, drift 0 |
| MySQL | `DATETIME` both | right | exact, `Utc` | no change, no drift |
| SQLite | same declared type | right | exact, `Utc` | no change; a filter bound equal to an old row's value to the tick misses it (measurement 4) |

`DateTime?` (`PrevUpdatedAt`) under `[UtcField]`: null and values round-trip on all four. `PlanRepair` skipped the type
change as lossy, and the drift check reported both columns.

## Change (2026-11-29)

- `AbstractDatabaseLogModel.CreatedAt` / `UpdatedAt` / `PrevUpdatedAt` are `[UtcField]`.
- `UtcDateTimeField.Read`: a column the reader reports as a plain `DateTime` is read as UTC (as `ToStorage` reads
  `Unspecified`); otherwise the `DateTimeOffset` path as before. This ends the read failure before the type change.
- `PlanRepair` emits the type change for a `[UtcField]` column still of the wall-clock type, through the new
  `UtcInstantColumnSql`: PostgreSQL `ALTER TABLE "T" ALTER COLUMN "c" TYPE TIMESTAMPTZ USING "c" AT TIME ZONE 'UTC'`,
  SQL Server `ALTER TABLE [T] ALTER COLUMN [c] DATETIMEOFFSET [NOT] NULL`; null (nothing) on MySQL and SQLite. It also
  covers a consumer's own `[UtcField]` additions, which is DraCode's TASK-235.
- Tests: `Task1027LogModelLiveTests` (PostgreSQL, UTC and Europe/Bratislava; SQL Server; MySQL) and
  `Task1027LogModelTests` (SQLite).
  - Red with the change stashed: all 3 PostgreSQL rows and both SQLite rows fail.
  - Without the tolerant read, exactly the two pre-change rows fail with `InvalidCastException`.
  - Without the repair arm, the same two fail on an empty plan.
- Regression: all 36 suites importing `Birko.Data.SQL` pass, live PostgreSQL 2657, SQL Server 2712, MySQL 2677,
  TimescaleDB, SQLite 3256, Views 4051, SQL 1280. Solution builds.
- Docs: Birko.Data.SQL CLAUDE.md, the PostgreSQL and SQL Server READMEs, Recent Updates.

## Open decision

The write before the type change on a non-UTC PostgreSQL session. The field cannot know its column's type at write time
(a field holds no connector), and no binding serves `timestamp` and `timestamptz` alike on a non-UTC session, the
TASK-263 reason. Options: (a) a deploy rule, type change first, documented, which is what ships now; (b) a guard at
first use that reads the column type and refuses writes to a `[UtcField]` column still `timestamp` when the session is
not UTC. Option (b) costs a catalogue query per table at initialisation.

**Measured 2026-11-29 (the Symbio session, read-only through the godzilla session):** Symbio's production PostgreSQL, and
the staging copy on the same server, runs `TimeZone = Etc/UTC`. Neither the container nor the stack sets `TZ` / `PGTZ`.
On it, either order (write first or type change first) stores the right instant. Symbio's pending-DDL ledger
(`docs/92-pending-ddl.md`) records the type change.

**Decided (the user, 2026-11-29): option (a).** The deployment rule ships; the guard is filed as [[TASK-1028]], to be
built when a non-UTC PostgreSQL deployment appears.
