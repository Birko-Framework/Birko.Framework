---
id: TASK-912
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-11
depends-on: [TASK-909]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Aggregates and reads: ordering and collation leftovers after TASK-909

## Context

Found by TASK-909 (2026-11-11), not fixed there:
- **MongoDB on a collection with a default collation:** store reads and counts (`Find`) and MongoDB views still follow
  the collation (measured for aggregates: `$match` matched `Zebra` for `== "zebra"`); only aggregates run with
  `Collation.Simple` now.
- **PostgreSQL NULL position for non-string keys:** an aggregate ORDER BY on an int or DateTime key puts NULL last; the
  in-memory oracle puts it first (NULL-first was added for string keys only).
- **Row order of Mongo/ES/Cosmos/Raven views** ordered by a string group key: not checked.
- **Guid and enums stored as text** as ordering keys may order differently in memory and on the servers (not measured).

## Acceptance criteria

- [x] Measure each (rule 54).
- [x] Fix or refuse by name; tests red before.

## Out of scope

- String GROUP BY merging (TASK-911).

## Outcome (2026-12-27), item by item, each measured live first (rule 54)

1. **MongoDB on a collection with a default collation:** fixed. Measured on a case-insensitive (strength 2) collection:
   `ReadAsync(x => x.Code == "zebra")` read `zebra` and `Zebra`, and **a filtered update changed both** (a wrong write,
   worse than the task said). Every store find, count, replace, delete and update now runs with `Collation.Simple`
   (`MongoCollation`, sync and async; on a find it also governs the sort). MongoDB views: on the fly merged `zebra` and
   `Zebra` into one group; the pipeline now runs with `Collation.Simple`. Persistent views were already right (a MongoDB
   view has the simple collation unless created with another, and refuses a different one per query, so it is queried
   without one). Tests: `Task912MongoCollationTests`, `Task912MongoViewCollationLiveTests`.
2. **PostgreSQL NULL position for non-string keys:** fixed. The aggregate edge contract's new case measured all twelve
   stores: PostgreSQL and TimescaleDB put a NULL int group key and a NULL `Min` last ascending (and first descending);
   the other ten matched C#. Store aggregates and aggregating views (on the fly and persistent: 16/16 cases failed on
   PostgreSQL) now order every key that can be NULL through `NullFirstOrderTerms` (the NULL-first term over the column or
   the aggregate, since PostgreSQL does not accept an alias inside an expression). Tests: the contract case
   (`Contract_An_ordering_by_a_nullable_key_puts_NULL_where_CSharp_does`), `Task912ViewNullKeyOrderTests` on four providers.
3. **Row order of Mongo/ES/Cosmos/Raven views by a string group key:** measured. MongoDB, Elasticsearch and Cosmos DB
   order as C#'s Ordinal, NULL first. **RavenDB was wrong**: `a apple Banana Zebra` (the default analyzer, case
   folded) where C# gives `Banana Zebra a apple`. A map-reduce view index now indexes string view columns as
   `FieldIndexing.Exact`. Tests: `Task912*ViewRowOrderLiveTests` in the four view projects.
4. **Guid and enums stored as text as ordering keys:** not measured here; filed as TASK-1158 together with two wider
   findings: a plain read's `ORDER BY` on PostgreSQL puts NULL last (no provider adds a NULL-first term outside
   aggregates and views), and SQL Server's Guid order in an `ORDER BY` (TASK-916 fixed comparisons only).

Proof the guards can fail: every new test failed on the old code (above). Suites, live: InMemory 547, JSON 549, XML 627,
Data.SQL 1294, SqLite 3576, SQL.Views 4122, SQL Server 3010, MySQL 2972, PostgreSQL 2955, TimescaleDB 262, MongoDB 640,
Elasticsearch 833, RavenDB 567, Cosmos DB 703; view suites MongoDB 51, Elasticsearch 49, Cosmos DB 178, RavenDB 23.
Specs respecced: backend-store-implementations, views-and-aggregation. **Note for consumers:** an existing persistent
RavenDB view picks up the exact indexing at its next `EnsureAsync` (the index is replaced and rebuilt).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
