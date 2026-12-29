---
id: TASK-1153
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Bulk insert accepts an async stream of rows

## Context

Asked by the FinStat session (its TASK-003, an import of up to 100,000 records), filed by the user's choice (2026-12-24). `PostgreSQLConnector.BulkInsertAsync(Type, IEnumerable<object>, ct)` takes an `IEnumerable`, so rows read asynchronously cannot feed it without buffering; FinStat drives Npgsql's binary COPY from an `IAsyncEnumerable` itself.

## Acceptance criteria

- [x] The SQL bulk insert accepts `IAsyncEnumerable<T>` on every provider that has a bulk path, streaming rather than buffering
- [x] Tests, live PostgreSQL included

## Outcome (2026-12-29)

**What changed.** `AsyncDataBaseBulkStore.CreateAsync(IAsyncEnumerable<T>, storeDelegate, ct)` creates the entities of an
async stream without holding them all. Each entity is prepared as it streams past, as the collection overload prepares
it (a null skipped, a missing `Guid` assigned, the delegate applied), inside the store's boundary (`AtomicallyAsync`).
It streams through the new `AbstractConnector.BulkInsertAsync(Type, IAsyncEnumerable<object>, ct)`:
- The stream is read in chunks of `BulkInsertStreamChunkSize` (5000).
- Each chunk goes to `BulkInsertChunkAsync`, which the four providers override with their existing native bulk insert:
  PostgreSQL COPY, MySQL multi-row INSERT, SQL Server SqlBulkCopy, SQLite's prepared INSERT loop. Any other connector
  inserts row by row.
- All chunks are written in one transaction: the ambient one, else `RunAtomicallyAsync`.
- An empty stream opens nothing. TimescaleDB inherits PostgreSQL's path.

**Judgement calls**
- *Bounded chunks rather than one statement.* A single COPY per stream would be possible on PostgreSQL only. Chunks reuse
  each provider's one bulk producer (no second implementation, rule 16), keep memory bounded at 5000 rows, and the
  transaction keeps it atomic.
- *Never retried.* SQLite's bulk path retries a busy database by re-running the write. A stream is read once, so a
  retry after rows were taken from it would insert only the rest. Inside `RunAtomicallyAsync` the chunk writes are not
  the connection's owner, so the retry does not apply; a stream failure fails loudly (rule 66). The collection
  overloads keep their retry, unchanged.
- *Store-level, not per store.* The five async SQL stores' collection overrides were identical, so the stream seam
  lives once in the base, with no per-store override.

**Tests.** `Task1153StreamedBulkInsertTests`, live on SQLite, PostgreSQL, MySQL and SQL Server, 12/12:
- 12,345 rows (a null, preset Guids, a store delegate) are all stored. The first chunk's write statements ran before
  the stream produced row 6000: PostgreSQL 1 COPY, SQL Server 1 INSERT BULK, MySQL 5 batches, SQLite 5000 inserts.
- A stream failing at row 7000 leaves nothing written.
- An empty stream writes nothing.
- Red before: the API did not exist. Against a buffering implementation (collect the stream, then the collection
  path), **4 of 12 failed**: the streaming check on all four providers. The other 8 are contract pins, not evidence.

**Found while testing (not a framework defect).** My first assertion (`BeEquivalentTo` over 12,345 ints) is quadratic
when rows come back in another order (MySQL and SQL Server cluster by the Guid key), and looked like a hang. Replaced
by a sorted `Equal`.

Respec: `bulk-filter-operations` gains the requirement and two scenarios; the new connector file is mapped to it.
`store-crud-contract`, `filter-expression-translation` and `schema-index-and-ddl` were re-stamped (no contradiction).
Docs: Birko.Data.SQL `README.md` and `CLAUDE.md`.

## Human test plan

N/A — fully covered by automated tests (live PostgreSQL included).
