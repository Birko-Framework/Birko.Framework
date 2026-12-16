---
id: TASK-1094
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-16
depends-on: []
blocks: []
related: []
pr: null
github-issue: null
jira-key: null
---

# PostgreSQL has no JSONB column type, though its docs said it did

## Context

Reported 2026-12-16 by the "Finstat models for Birko.Framework" session, verified here: `Birko.Data.SQL.PostgreSQL`'s
CLAUDE.md listed `JSONB → string (or mapped object)` and `ARRAY → T[]`, and its README said "Native support for UUID,
JSONB, arrays", but `PostgreSQLConnector`'s `DbType` → column-type switch has neither: a `string` is `TEXT` /
`VARCHAR(n)`, an `object` or `byte[]` is `BYTEA`, and no `*.cs` under `Birko.Data.SQL*` mentions `jsonb`. The docs were
corrected on 2026-12-16 to say so and point here.

Who wants it: the FinStat-on-Birko plan, for a prebuilt per-company document that may later be queried by content. It
does not block the imports (raw records go into `TEXT`).

## Acceptance criteria

- [ ] Decide the declaration with the user: a field attribute (e.g. `[JsonField]`) or a CLR shape, and what it maps to
      on the other SQL providers (MSSQL `NVARCHAR(MAX)` + `ISJSON`, MySQL `JSON`, SQLite `TEXT`) — or PostgreSQL only
- [ ] A declared JSON column is created as `JSONB` on PostgreSQL and round-trips a value
- [ ] Whether array columns are in scope is decided (they are documented as missing too)
- [ ] The PostgreSQL CLAUDE.md / README describe what was built

## Human test plan

N/A — fully covered by automated tests: a schema and round-trip contract, asserted by the PostgreSQL live suite.
