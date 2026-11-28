---
id: TASK-268
parent: EPIC-014
feature: FEATURE-014
status: done
priority: P2
assignee: ai
created: 2026-08-21
depends-on: []
blocks: []
related: [TASK-257, TASK-263]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Two small SQL field-mapping gaps found while typing MSSql's string columns

## Context — grouped spawn from TASK-257

Two unrelated-but-adjacent items surfaced while auditing `CreateAbstractField` and the provider
`ConvertType` arms. Grouped because each is a few lines, both live in the same two files, and doing them
together costs one review instead of two — per § Conventions, *several small ones from the same thread →
one grouped task, not six.*

### 1. `TimeOnlyField` declares the widest string type on every provider despite being fixed-width

`Birko.Data.SQL/SQL/Fields/TimeOnlyField.cs:46-54` is an `AbstractField` with `DbType.String` — **not** a
`CharField` — so it falls into every provider's unbounded-string branch: `NVARCHAR(MAX)` on MSSql (as of
TASK-257; it was `TEXT` before), `TEXT` on PostgreSQL and SQLite, `LONGTEXT` on MySQL.

Its own doc (`:27-33`) argues the stored shape is a fixed-width culture-independent `HH:mm:ss` and that this
"compares correctly with `<`, `>` and `BETWEEN`". That claim was **false on MSSql** for the whole life of the
framework, because `TEXT` cannot be used with `ORDER BY` or a comparison at all (Msg 306 / 402) — TASK-257
fixed it incidentally by making the column `NVARCHAR(MAX)`.

The column is 8 characters by construction (`TimeOnlyField.Format`). Declaring it as a bounded 8-character
field would make the documented ordering guarantee true by construction on every provider, allow it to be
indexed (an unbounded string cannot be an index key on MSSql or MySQL), and needs no per-provider branch.

### 2. `CharField.Lenght` is `int?`, so `NVARCHAR()` / `VARCHAR()` is a reachable syntax error

`CharField.cs:11` declares `public int? Lenght = 1`. Three connectors interpolate it directly —
`MSSqlConnector` (`NVARCHAR({0})`), `MySQLConnector` and `PostgreSQLConnector` (`VARCHAR({0})`) — so a null
length renders `NVARCHAR()`, a syntax error on every one of them.

**Not reachable from a model**: `AbstractField.CreateAbstractField` constructs `CharField` only at `:332`
(literal `1`, for a CLR `char`) and `:343` (guarded by `length != null && length > 0`). It *is* reachable
from public surface — `new CharField(property, name, lenght: null)` — and `ConvertType`/`FieldDefinition`
are public.

A decision rather than a defect: either give the constructor a non-null default and refuse null, or have the
three connectors fall back. Refusing at construction is the § SH-H037 shape (a mapper that cannot express
something refuses rather than emitting something broken) and keeps the connectors free of a guard each.

## Acceptance criteria

- [x] `TimeOnly` columns declare a bounded 8-character type on all four providers, and a test asserts the
      declared type per provider (SQLite will still report `TEXT`/affinity — pin what it actually does
      rather than what it ought to, as TASK-263 did for its `INTEGER`/ISO-text mismatch).
- [x] `TimeOnly` ordering asserted against a **real** server for at least one provider, since the ordering
      guarantee is the reason the change is worth making.
- [x] `CharField` with a null length either cannot be constructed, or produces valid DDL — decided, with
      the reason recorded, and covered by a test on the chosen behaviour.
- [x] Confirm no existing entity's column type changes in a way that breaks stored data. A `TimeOnly`
      column narrowing from an unbounded type to 8 characters only affects **new** tables (nothing
      reconciles an existing one — see TASK-257), so state that explicitly.
- [x] Proven able to fail.

## Evidence 2026-11-28

- **How:** `AbstractField.TextLength` (null by default): a `CharField` answers its length, `TimeOnlyField` answers 8,
  and the SQL Server, MySQL and PostgreSQL `ConvertType` render `NVARCHAR(n)` / `VARCHAR(n)` from it instead of
  testing for `CharField`. `TimeOnlyField` was not made a `CharField`: a view's MIN / MAX over a `CharField` source
  becomes a text `CharFunction` (`FunctionField`), which would read text into a `TimeOnly` property.
- **`CharField` null length: refused at construction** (`ArgumentOutOfRangeException`, also for 0 and negative),
  once, rather than a guard in each connector (SH-H037); a length set to null afterwards falls back to the provider's
  unbounded text, which is valid DDL.
- **Declared types** (`Birko.Data.SQL.Providers.Tests/Task268FieldTypeMappingTests`): `NVARCHAR(8)` SQL Server,
  `VARCHAR(8)` MySQL and PostgreSQL, `TEXT` SQLite (pinned). **Red** with `TextLength` present but unused: 7 of 8
  failed; the SQLite pin passed both ways.
- **Live ordering** (`TimeOnlyOrderContract`, new, on SQLite and live PostgreSQL, MySQL, SQL Server): an ORDER BY,
  `<` and `>` on `TimeOnly` / `TimeOnly?` answer what C# answers, and values round-trip. EnsureColumns tests (which add
  TimeOnly columns) pass on all four.
- **Existing tables (the user's decision, 2026-11-28):** a table created before keeps its unbounded column, so stored
  data is untouched. The sweep caught two things, both fixed: SQL Server's TASK-257 pin
  (`A_TimeOnly_column_declares_nvarchar_max_not_text`) asserted `NVARCHAR(MAX)` and is updated to `NVARCHAR(8)`; and a
  null field passed to the public `ConvertType` threw after the providers read `field.TextLength` (a pin asserts it
  yields the unbounded type), so the check is the pattern `field is { TextLength: int n }`. Then SQL.Tests 1280,
  Providers 73, SQLite 3254, Views 4051, the other SQL suites, live PostgreSQL 2654, MySQL 2676, SQL Server 2710 pass.
  The criterion's "nothing reconciles an existing one" is no longer true: the drift check
  (TASK-269 and later) reports it as a TypeMismatch, and Symbio's `deploy.sh` stops a release on drift. The repair plan
  does not print an ALTER for a type change (left to the operator). Affected consumer columns: Symbio
  `DeviceAutomations.ActiveTimeFrom` / `ActiveTimeTo` (PostgreSQL in production). The user chose to narrow and tell
  Symbio before it lands.

## Out of scope

- The string arm on MSSql — TASK-257, done.
- Binary index keys and wide composites — TASK-266.

## Human test plan

- [ ] N/A — mechanical; the proof is the declared column type and a correctly ordered result set.
