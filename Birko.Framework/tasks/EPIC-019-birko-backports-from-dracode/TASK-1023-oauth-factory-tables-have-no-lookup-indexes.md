---
id: TASK-1023
parent: EPIC-019
feature: FEATURE-026
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: [TASK-1013]
blocks: []
related: [TASK-1013]
findings: []
pr: null
github-issue: null
jira-key: null
---

# OAuth factory-store tables have no index on the values they are looked up by

## Context

Found at [[TASK-1013]] on 2026-11-28; the user chose a follow-up task over doing it in TASK-1013.

The SQLite OAuth package indexed `oauth_clients.ClientId` and the refresh-token hash (`[IndexedField]`, Birko.Data.SQL).
TASK-1013's entities live in the core OAuth package, which does not reference Birko.Data.SQL, so they carry
DataAnnotations only, and a table the factory stores create gets no index. Existing tables (written by the SQLite package)
keep theirs. Lookups by client id, token hash, code, device and user code, and consent (user, client) then scan the
table on SQL (and on MongoDB, which also creates indexes from declarations where the store supports it).

## Acceptance criteria

- [x] A new table (and collection, where the backend creates indexes from a declaration) has an index on every value the
  OAuth stores look up by, without the core OAuth package depending on Birko.Data.SQL (for example a registration from
  the OAuth package, as `SqLiteOAuthTables` registers its tables, or a backend-neutral index declaration if one exists).
- [x] A test shows the index exists on a fresh database for each SQL provider (and MongoDB if covered).
- [x] An existing database written by the SQLite package is still read and written (the TASK-1013 legacy test passes).

## Human test plan

N/A — fully covered by automated tests.

## Decision (2026-12-01, the user): a store-factory index capability

Chosen over a backend-neutral `[Indexed]` attribute read by SQL alone. A new store-factory capability ensures
`IndexDefinition`s through each backend's existing `IIndexManager`, resolving the type's table, collection or index name
itself. The OAuth stores declare their indexes and ensure them, so SQL, MongoDB, Cosmos DB and Elasticsearch all get
them. Done after [[TASK-1024]], whose one name resolver this capability uses for the NoSQL scope.

## Outcome (2026-12-01)

- **Capability:** `IIndexingStoreFactory.EnsureIndexesAsync(modelType, indexes)` and `IndexEnsureFailure`
  (Birko.Data.Patterns/IndexManagement). It creates each missing index one at a time on the storage the factory names
  (SQL: `DataBase.LoadTable`; MongoDB: `StorageName.Of`) and returns the failures instead of throwing. Field names are
  property names, resolved to columns from the table's metadata (rule 15) or to element names from the BSON class map;
  an unknown one is refused, as a failure.
- **Implemented by** the four SQL providers' factories (through `SqlStoreFactory<T>` and a provider `NewIndexManager`;
  a table in a named schema is refused) and MongoDB's (through its own store's client, `IMongoConnectedStore`). Cosmos
  DB and Elasticsearch index every field already, so they do not implement it.
- **OAuth:** `OAuthServerStoreIndexes` declares the eight indexes. Each factory store ensures its own on first use
  (`LazyStoreIndexes`):
  - a failure is reported to `AddOAuthServerStores(factory, onIndexFailure)`, else to `Trace.TraceWarning`;
  - an ensure that throws is retried by the next call, and `DestroyAsync` resets the ensure;
  - an index that could not be built is retried at the next process start;
  - a caller's token stops only its own wait.

  `OAuthServerStoreIndexes.EnsureAsync(factory)` covers all five types and throws `AggregateException`.
  OAuth.Server now imports Birko.Data.Patterns, which brings Repositories and Rules; both consumers already import all
  three (measured).
- **Found by the live test:** `AuthorizationCode.Code`, `DeviceCodeRecord.DeviceCode` / `UserCode` and
  `ConsentRecord.UserId` / `ClientId` were unbounded, which SQL Server and MySQL cannot index (the code index failed
  there). They are `[MaxLength(200)]` now. A table those two created earlier needs the ALTER recorded in
  Birko.Security.OAuth.Server/CLAUDE.md; no consumer has one.
- **Tests:**
  - The contract's `Each_store_creates_its_lookup_indexes_on_first_use` runs on all nine backends and checks existence
    on SQLite, PostgreSQL, MySQL, SQL Server and MongoDB.
  - `OAuthStoreIndexFailureTests` (8): reported failures, a thrown ensure, retry, reset on destroy, a throwing
    callback, an unknown field, and the explicit ensure throwing, creating on SQLite, and a no-op without the
    capability.
  - Red: with the lazy ensure disabled, 3 tests failed (the SQLite index check and the two callback tests). The retry
    test caught a real bug: an ensure that throws synchronously reset itself before its task was stored, so the retry
    never happened. `RunAsync` now yields first.
  - The OAuth store-factory suite passes 281/281 live with `BIRKO_REQUIRE_LIVE=1`, including the TASK-1013 legacy SQLite
    database test. OAuth.Server 76, AspNetCore 13, InMemory 26, Data.StoreFactory 26, MongoDB 549 and SQL.SqLite 3256
    pass, and Symbio.Birko builds.
- **Close-gate review (code-review, medium), 8 findings, all acted on:**
  - retry: after a thrown ensure and on destroy; not per call for indexes that could not be built;
  - the default sink: `Trace`;
  - cancellation: `WaitAsync`;
  - property names mapped to columns and elements;
  - the existing-table ALTER documented;
  - the duplicated `inheritdoc`;
  - `EnsureAsync` collects every type's failure, and the lazy failure's scope is left empty rather than guessed;
  - MongoDB takes its client through `IMongoConnectedStore`, and like SQL needs the caller to initialise.
