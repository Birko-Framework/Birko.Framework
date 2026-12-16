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

## Research (2026-12-16)

The framework has both mechanisms a JSON column needs, unused for JSON so far:
- **Field transformer:** `AbstractField.ToStorage(raw)` / `Read(...)`, as `TimeOnlyField` converts `TimeOnly` to and from
  text in a column type of its choosing.
- **Value-typed parameters:** a provider's `CreateParameter(command, name, value)` override, as SQL Server types a
  `DateTime` as `DateTime2` (TASK-656, rulebook #28). The seam sees the value, never the column.

The providers' documentation:
- **PostgreSQL (Npgsql docs):** a string written to `jsonb` must be `NpgsqlDbType.Jsonb`, "otherwise Npgsql sends a
  `text` parameter which is incompatible". Reads return `string`.
- **SQL Server (Microsoft docs):** native `json` exists only in SQL Server 2025 / Azure SQL and needs SqlClient 6+. Before
  that, `nvarchar` with `ISJSON()` as the check.
- **MySQL 8:** `JSON` accepts a string and rejects invalid JSON (error 3140).
- **SQLite:** JSON is ordinary `TEXT` ("not possible to add a new JSON type"); `json_valid()` checks it.

## Decisions (the user's, 2026-12-16)

- **Declaration:** `[JsonField]` on a property, of type `string` (stored as is) or any other class (serialized on write
  and deserialized on read by the field, through `ISerializer` — the `TimeOnlyField` transformer pattern).
- **Columns:** PostgreSQL `JSONB`, MySQL `JSON`, SQLite `TEXT`, SQL Server `NVARCHAR(MAX)` with `CHECK (ISJSON(col) = 1)`.
- **PostgreSQL parameter:** `ToStorage` returns a `JsonText` marker so the PostgreSQL `CreateParameter` sets
  `NpgsqlDbType.Jsonb`; the other providers unwrap it to a string.
- **Out of scope:** querying inside the JSON from a C# filter (filters translate to columns only) — raw SQL until a
  separate task; array columns.

## Acceptance criteria

- [x] Decide the declaration with the user (above)
- [ ] `[JsonField]` on a `string` and on a class property creates the decided column on each SQL provider
- [ ] A value round-trips on each provider: written, read back equal (a class through its serializer)
- [ ] PostgreSQL binds the value as `jsonb`; SQL Server refuses invalid JSON through the check constraint
- [ ] The PostgreSQL / SQL / SQL Server / MySQL / SQLite CLAUDE.md and README describe it; the "no JSONB" notes are removed

## Human test plan

N/A — fully covered by automated tests: a schema and round-trip contract, asserted by the PostgreSQL live suite.
