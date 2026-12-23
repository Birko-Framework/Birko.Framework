---
id: TASK-1024
parent: EPIC-019
feature: FEATURE-026
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: []
blocks: []
related: [TASK-1013, TASK-990]
findings: []
pr: null
github-issue: null
jira-key: null
---

# MongoDB, Cosmos DB and Elasticsearch name a type's collection by its `[Table]` attribute, as SQL does

## Context

DraCode observed at its TASK-988/990 human test that one model gets different names per backend: SQL uses the `[Table]`
name, MongoDB the class name. Checked 2026-11-28: **no NoSQL backend reads `[Table]`**; only SQL does
(`Birko.Data.SQL/SQL/DataBase_Table.cs`, which accepts `Birko.Data.SQL.Attributes.Table` and the BCL
`System.ComponentModel.DataAnnotations.Schema.TableAttribute`).

| Backend | Name today | Where |
|---|---|---|
| MongoDB | class name | `MongoDBClient.GetCollection` (`collectionName ?? typeof(T).Name`) |
| Cosmos DB | container name from settings, else class name | `AsyncCosmosDBStore.EnsureDatabaseAndContainerExistAsync` |
| Elasticsearch | `{settings.Name}_{IndexSettings name for the type, else class name}`, sanitized | `ElasticSearchStoreHelper.ResolveIndexName` |
| RavenDB | Raven's convention (pluralized class name), also part of every document id | `Conventions.GetCollectionName`, `RavenDocumentId` |

TASK-1013's OAuth models carry `[Table]` (the SQLite OAuth package's table names), so on a store factory the same OAuth
data is `oauth_clients` on SQL and `OAuthClientEntity` on MongoDB.

The user approved filing this on 2026-11-28, as recommended: the BCL attribute (the NoSQL packages do not reference
Birko.Data.SQL), an explicit name in settings keeps winning, RavenDB left out.

DraCode (2026-11-28): it has no MongoDB, Cosmos DB or Elasticsearch data under class-named collections (its server runs
on SQLite), so nothing on its side argues against on-by-default. Symbio's data was not checked; check it before deciding.

## Acceptance criteria

- [x] MongoDB, Cosmos DB and Elasticsearch use the BCL `TableAttribute`'s name for a type that carries it, when no
  explicit name is configured (Mongo `collectionName` argument, Cosmos container name, ES `IndexSettings`); a type without
  it keeps the class name. One resolver, not one per backend (rule 16: one producer for a name).
- [x] Decide, with the user, whether this is on by default or opt-in: on by default **renames** the collection/index of
  every type that already carries `[Table]`, so existing data under the class name reads as empty. Whichever is chosen,
  the change is listed as breaking in the Recent Updates entry and each backend's README.
- [x] RavenDB stays as it is: its collection name is part of every document id, so renaming orphans existing documents.
  Recorded in the RavenDB README as a known difference.
- [x] Tests per backend (live where the backend is live): a `[Table]` type lands under that name; an explicit settings
  name wins over it; a type without it keeps the class name.
- [x] The TASK-1013 OAuth contract still passes on all nine backends.

## Human test plan

1. On a scratch MongoDB database, run DraCode's store factory against MongoDB and issue one OAuth client.
2. List the collections (`db.getCollectionNames()`): the client is in `oauth_clients`, as on SQL.

## Out of scope

- RavenDB collection names (see above).
- Migrating data already stored under class-named collections.

## Decision (2026-12-01, the user): on by default

Every type carrying the BCL `[Table]` gets that name on MongoDB, Cosmos DB and Elasticsearch, unless a name is configured
explicitly. Checked before deciding: DraCode runs on SQLite (no NoSQL data), and Symbio's MongoDB, Cosmos DB and
Elasticsearch providers hold no data (it runs on SQLite and PostgreSQL), so no current consumer's data is orphaned.
Listed as breaking all the same. RavenDB is unchanged.

## Outcome (2026-12-01)

- One resolver, `Birko.Data.Models.StorageName.Of(type)` (Birko.Data.Core):
  - the BCL `[Table]` name, as `schema.name` when it names a schema, else the class name;
  - read on the type itself, as SQL reads it, since the attribute is not inherited;
  - a weak cache, so a type from an unloadable plugin context can still unload.
- Callers: MongoDB (`MongoDBClient.GetCollection` / `DropCollection`, both stores' `Destroy`, `MongoViewTranslator`'s
  collection lookups, `LocalizationMongoIndexes`), Cosmos DB (both stores' container fallback) and Elasticsearch
  (`ResolveIndexName`'s fallback, `ElasticSearchViewIndexResolver`). An explicit name still wins everywhere.
- Tests:
  - `StorageNameTests` (5).
  - Live `Task1024TableNameLiveTests` on MongoDB (4), Cosmos DB (4, async and sync) and Elasticsearch (3). Red before
    the change: the `[Table]` cases failed on all three backends, and the explicit and class-name cases passed both
    before and after.
- Regression, live with `BIRKO_REQUIRE_LIVE=1`: all 28 test projects that import the MongoDB, Cosmos DB or
  Elasticsearch packages pass. The OAuth store-factory contract passes 264/264 on all nine backends.
  - EventSourcing.MongoDB failed 14 tests at first because its standalone MongoDB container had stopped; with it
    started, 27/27.
  - Elasticsearch failed one test in the first run and passed in full on the rerun. Its name was not captured, so it is
    recorded here as a failure that did not reproduce.
  - The suites the review fixes touched were run again: Core 147, MongoDB 549, MongoDB.Views 42, Sync.MongoDb 6, the
    BackgroundJobs suites. Symbio.Birko builds.
- Close-gate review (code-review, medium), 7 findings:
  - Fixed: two schemas sharing one collection (the schema now prefixes the name); Mongo view joins could collide in
    one `$lookup` field (that field keeps the class name); three stale model comments; the strong cache (now weak); the
    READMEs now say only the BCL attribute is read.
  - Filed: the pre-existing Elasticsearch view index mismatch, as [[TASK-1036]].
  - Documented, not changed: a `[Table]` name the backend cannot store is refused by the backend's own error.
- Docs: Recent Updates (breaking) and the MongoDB, Cosmos DB and Elasticsearch READMEs, each with how to recover data
  stored under the old class name. The RavenDB README records why RavenDB keeps its own naming. Recent Updates was over
  budget, so TASK-942's entry rolled into CHANGELOG.md.
- At `verify`: the human test plan (DraCode's store factory on MongoDB, the client found in `oauth_clients`) has not
  been run. DraCode was asked to run it.
- **Human test passed (2026-12-02, DraCode, run by its session on DraCode main 808d353 against Birko 55d20fb0):** a
  throwaway server with `KoboldLair:Data:Provider=MongoDB` on a fresh database. `POST /api/v1/keys` returned 201, and
  `db.getCollectionNames()` showed `["ServiceKeyEntity", "oauth_clients"]`. The client document carried its fields, `GET
  /api/v1/keys` listed it, and a `client_credentials` token request with it returned 200, so the factory store also reads
  it back. The database was dropped afterwards. `ServiceKeyEntity` is DraCode's own registry type without `[Table]`, so
  DraCode files that on its side. Done.
