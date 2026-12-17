---
id: TASK-1094
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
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

# PostgreSQL has no JSONB column type, though its docs said it did → [JsonField] on every SQL provider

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
- **Scalars (2026-12-17, the user's call on the recommendation):** documents only, on every provider. Measured on SQL
  Server 2022: `ISJSON(x)` is 0 for `42`, `true` and `"x"`; `ISJSON(x, VALUE)` accepts them but is 2022+ only. So a
  property type that serializes to a scalar is refused at mapping, and text that is not an object or array at write.

## Acceptance criteria

- [x] Decide the declaration with the user (above)
- [x] `[JsonField]` on a `string` and on a class property creates the decided column on each SQL provider
- [x] A value round-trips on each provider: written, read back equal (a class through its serializer)
- [x] PostgreSQL binds the value as `jsonb`; SQL Server refuses invalid JSON through the check constraint
- [x] The PostgreSQL / SQL / SQL Server / MySQL / SQLite CLAUDE.md and README describe it; the "no JSONB" notes are removed

## Human test plan

N/A — fully covered by automated tests: a schema and round-trip contract, asserted by the PostgreSQL live suite.

## Outcome

`[JsonField]` (Birko.Data.SQL.Attributes) maps a property to a JSON document column through the new `JsonColumnField`:
`JSONB` on PostgreSQL, `JSON` on MySQL, `TEXT` on SQLite, `NVARCHAR(MAX)` with `CHECK (ISJSON(col) = 1)` on SQL Server.
A property declared `string` is stored as text; any other type is serialized with System.Text.Json web defaults
(camelCase) and deserialized on read. The stored value is a `JsonText` marker, so PostgreSQL binds it as `jsonb` (Npgsql
requires it) in parameters and its binary `COPY`, and every other path binds the text: the base `CreateParameter`, MySQL's
multi-row insert, SQL Server's bulk `DataTable`, SQLite's bulk insert. The cross-assembly attribute rebuild knows it.

Documents only (the user's decision, after measuring SQL Server's ISJSON): a scalar-typed property (decided by the
serializer's own metadata, `JsonTypeInfoKind.None`) is refused at mapping, and text that is not an object or array is
refused at write, on every path. Refused with it (rule 41): a key, unique, `[IndexedField]`, `[CompositeIndex]`, length,
precision, scale, UTC. A filter or rule comparing it by value throws (each provider compares JSON differently; a null
check is allowed). Nullable unless `[RequiredField]`; a required column added to a populated table back-fills its default
text. SQL Server bulk-copies such a table with `CheckConstraints`, and its `DropColumnSql` drops any check on a column
before the column, also when a migration names it through a plain field.

Tests: SQLite 9 in-process; live PostgreSQL 4, MySQL 3, SQL Server 5. Without this change none compiles (`[JsonField]`
did not exist), so all fail on HEAD. All 36 test projects importing the SQL code pass with the live servers. The first
regression run hit the test servers going down (PostgreSQL and MySQL stopped from outside this session, SQL Server
killed for memory); after restarting them the 14 affected suites pass.

Merge gate, correctness: pass 1, 9 findings, all fixed (MySQL bulk, required-column default, attribute combinations
refused, filter comparisons refused, scalars (the user's decision after measuring), SQL Server bulk check constraints,
the check blocking a column drop, index keys, an `object` property holding a string). Pass 2, 2 fixed (a migration's
drop through a plain field; the rule path). Pass 3: the scalar check now asks the serializer (byte[], Uri, Half slipped
the hand list); "DEFAULT after CHECK may not parse" refuted by measurement (SQL Server 2022 accepts it and back-fills).

## Progress log

- 2026-12-16 picked by the user ("implement") after the decisions above
- 2026-12-16/17 implemented: JsonField attribute, JsonColumnField + JsonText, the four providers' column types and parameter/bulk paths, filter and rule refusals, SQL Server DropColumnSql and bulk check constraints; 21 tests (SQLite 9, PostgreSQL 4, MySQL 3, SQL Server 5) green; 36 SQL-importing suites green on live servers; three review passes (11 findings fixed, 1 refuted by measurement, 1 decided by the user); docs (SQL, PostgreSQL, MySQL, SQL Server, SQLite) and spec schema-index-and-ddl updated
