---
id: TASK-1150
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-12]
pr: null
github-issue: null
jira-key: null
---

# Store reads ordered by a string sort by the process culture on the in-memory, JSON, XML and InfluxDB stores

## Context

Found at TASK-1145. `OrderByHelper.ApplyTo(IEnumerable<T>, OrderBy<T>)` sorts with the default comparer, so a store read
ordered by a string property (`Read(filter, orderBy, …)`) on the in-memory, JSON, XML and InfluxDB stores orders strings
in the current culture (`"apple"` before `"Banana"`), and a page holds different rows on machines with different
cultures. The SQL stores order by the column's collation, the document servers by their own rules. TASK-909 settled the
order for aggregates (ordinal); nothing settles it for entity reads. TASK-1145 added an overload taking a comparer, used
only by the Elasticsearch grouped view.

**Decided by the user (2026-12-28), with TASK-1158:** every store's sorted read follows C#'s order: strings ordinal, NULL first ascending, Guid as `Guid.CompareTo`. In-memory stores use an ordinal comparer; SQL adds the ordinal key, the NULL-first term and the Guid key; a store with no form refuses a string ORDER BY by name.

## Acceptance criteria

- [x] Decide (the user) what order a store read by a string promises across backends, and record it
- [x] The in-memory backends follow it, with tests; any backend that cannot is refused or documented by name

## Outcome (2026-12-28), with TASK-1158

**Decision (the user):** every store's sorted read follows C#'s order: strings ordinal, NULL first ascending (last
descending), a Guid as `Guid.CompareTo`; a store with no such form refuses by name.

**Measured first (rule 54)**, a new shared case on all twelve stores
(`AggregateEdgeContract.Contract_A_sorted_read_returns_rows_in_CSharp_order`: text, nullable int, Guid; asc, desc, paged):
- strings in the culture's order: InMemory, JSON, XML (and InfluxDB, same helper); in the column's collation: SQL Server,
  MySQL, PostgreSQL, TimescaleDB; case-folded: RavenDB; Elasticsearch ascending only (missing values last);
- NULL last ascending: PostgreSQL, TimescaleDB, Elasticsearch;
- Guid by its last group: SQL Server;
- already right: SQLite, MongoDB, Cosmos DB.

**Fixed:**
- `OrderByHelper.ApplyTo(source, orderBy)` compares with `AggregateMath.ValueComparer(Ordinal)` (in-memory, JSON, XML,
  InfluxDB, RavenDB views).
- SQL reads: `AbstractConnectorBase.ExactOrderFields`, after the identifier resolution, renders each key by its field:
  string/char → `OrdinalOrderTerms` (Ordinal key, NULL first), Guid → `GuidOrderTerm` (SQL Server: the "D" text under
  `Latin1_General_100_BIN2`, TASK-916's key), other nullable → `NullFirstOrderTerms`.
- Elasticsearch: a sort's missing value is `_first` ascending, `_last` descending.
- RavenDB: a string sort key is refused by name (sorted case-folded; no ordinal sort in its query API). Declared as an
  inverted test (`RefusesReadOrder`), so the day it answers the declaration goes.

**Proof:** the new case failed on the old code exactly as listed above (the measurement), and passes on all twelve now.
One pin updated: `OrderByResolutionTests.Remapped_property_is_emitted_under_its_column_name` checked the literal
`ORDER BY label_col ASC`; it now expects `ORDER BY (label_col) COLLATE birko_ordinal ASC` (still the remapped column).

**Cost, recorded:** ordering by an expression (the Ordinal key, the NULL-first term) cannot use a plain index on the
column, so a large sorted read on the servers sorts instead of walking an index (TASK-911 measured about 9x for the
exact GROUP BY on SQL Server). Not measured for reads here; a consumer paging large tables by a string key should watch it.
**Not changed:** a non-aggregating SQL view's ORDER BY (the views spec keeps its string keys unchanged).

**Behaviour change for consumers:** pages ordered by a string, a nullable column (PostgreSQL) or a Guid (SQL Server) can
hold other rows than before; a RavenDB read ordered by a string property now throws `NotSupportedException`.

Suites, live: InMemory 554, JSON 556, XML 634, Data.SQL 1294, SqLite 3590, SQL.Views 4122, SQL Server 3017, MySQL 2979,
PostgreSQL 2965, TimescaleDB 272, MongoDB 647, Elasticsearch 840, RavenDB 574, Cosmos DB 710, InfluxDB 92, Patterns 168,
and every RavenDB/Influx consumer suite (BackgroundJobs, EventSourcing, Localization, Migrations, ViewModel, Views,
StoreFactory, Sync, Outbox, Grants, OAuth, Workflow). Specs bulk-filter-operations and store-crud-contract respecced.

## Human test plan

N/A — fully covered by automated tests.
