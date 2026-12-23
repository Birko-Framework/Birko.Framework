---
id: TASK-1128
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-06]
pr: null
github-issue: null
jira-key: null
---

# A view built on SQL Server still writes boolean join constants as TRUE/FALSE

## Context

Read from code: `ViewSqlGenerator` passes no bool-literal renderer to `ViewSelectSqlBuilder`, so a bool join constant renders as `TRUE`/`FALSE` even with a SQL Server connector. TASK-717 measured SQL Server refusing that literal.

Spec area: `migrations`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [x] Reproduced on the live SQL Server suite (a view whose join compares a bool to a constant), or closed with the evidence
- [x] If real: the constant renders in the connector's dialect (1/0 on SQL Server), with a live test

## Outcome (2026-12-23)

**Reproduced on SQL Server 2022** (the local live-test container, as live-tests.yml runs it): a view type whose join
requires `Active = true`, created through a migration, failed with **`Invalid column name 'TRUE'`**: `ViewSqlGenerator`
passed the shared `ViewSelectSqlBuilder` no bool renderer, so the constant was written `TRUE`, which SQL Server reads as a
column name.

**Fix:** the generator passes the connector's own bool literal, `DefaultValueLiteral(bool)`: `1` / `0` on SQL Server,
MySQL and SQLite, `TRUE` / `FALSE` on PostgreSQL (its override); without a connector, `TRUE` / `FALSE` as before. Not the
connector's `ViewBoolLiteral`: SQL Server's override of that lives in `Birko.Data.SQL.MSSql.View`, which a project running
view migrations need not import (this test project does not), while `DefaultValueLiteral` is in the base connector.

**Pinned:** `Task1128MigrationViewBoolConstantLiveTests`: on SQL Server (needs `BIRKO_MSSQL_HOST`) the generated SQL has no
`TRUE` and the view is created with the 2 active rows, **failing before the fix** with SQL Server's error; on SQLite (runs
everywhere) the same view keeps the 2 active rows with `1`. View.Migrations 49/49 (SQL Server live), Data.SQL 1288,
Data.Migrations.SQL 267, Data.SQL.Views 4051 (its SQL Server live tests included). Spec `migrations` respecced.

**Environment note:** on this machine the SQL client's `tcp:localhost,1433` did not reach the container, while
`127.0.0.1` did (the existing SQL Server live tests failed the same way with `localhost`); run them with
`BIRKO_MSSQL_HOST=127.0.0.1`.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
