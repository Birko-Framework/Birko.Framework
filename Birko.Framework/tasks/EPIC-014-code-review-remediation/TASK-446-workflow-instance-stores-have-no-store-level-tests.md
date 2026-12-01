---
id: TASK-446
parent: EPIC-014
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-09-16
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# All seven workflow instance stores have zero store-level tests, and that is where two high findings lived

## Context

Spawned by [[TASK-315]]'s close gate (`/tasks close` step 5d) from a "flagged, not fixed" note in its
Outcome. Measured 2026-09-16 while fixing `SH-H056` + `SH-H057`:

- All seven backend test projects — `Birko.Workflow.{SQL,JSON,XML,MongoDB,RavenDB,ElasticSearch,CosmosDB}.Tests`
  — contain exactly **one file each**, and every one of them tests only the **model**
  (`*WorkflowInstanceModelTests.cs`: `FromInstance` / `ToInstance` / `UpdateFromInstance`).
- **Nothing tested a store.** Not `SaveAsync`, not `LoadAsync`, not `DeleteAsync`, not any `Find*`.
- `IWorkflowInstanceStore` has **0** callers in the framework (`WorkflowEngine` never touches it), **0**
  construction sites in any test, and **0** `.cs` files across all 16 consumer repos.

That is not a coincidence with TASK-315: it is the reason both findings survived. `SH-H057` — every
backend relabelling and overwriting another workflow's row — would have been caught by any two-workflow
round-trip test, and the whole eight-suite run stayed green through the entire fix until the 12 new
tests were written.

TASK-315 left this behind deliberately rather than widening: its `## Out of scope` records that test
coverage was excluded from the spec-harvest sweep, so a missing test was not a finding there. It *is*
work, it names no owner, and 5d's rule is that such a bullet gets an id rather than a paragraph.

**What TASK-315 already added**, so this task starts from it rather than repeating it:

- `Birko.Workflow.Tests/WorkflowInstanceOwnershipTests.cs` — the shared guard, plus a **cross-backend
  source scan** that reads all seven store sources and fails when one drops the ownership guard or the
  workflow scope. That scan exists precisely because six of the seven cannot be exercised offline.
- `Birko.Workflow.JSON.Tests/JsonWorkflowInstanceStoreOwnershipTests.cs` — the one end-to-end store
  suite, on the offline-reachable backend, asserting observed row state.

## Rescoped 2026-11-04 — part of this was done by later work

Found re-checking EPIC-014's open tasks against the code. **Done:** Elasticsearch has a store-level suite (`ElasticSearchWorkflowInstanceStoreLiveTests`, [[TASK-615]],
`94b27333`), and JSON has its ownership suite.
**Remaining, and this is the task now:** store-level tests for the SQL, XML, MongoDB, RavenDB and Cosmos DB workflow
instance stores, which still test only the model.

## Acceptance criteria

- [x] Each of the seven backends has a store-level suite covering the `IWorkflowInstanceStore` contract
      end to end — `SaveAsync` insert **and** update, `LoadAsync` hit and miss, `DeleteAsync` hit and
      miss, and all three `Find*` queries including their `limit` and `UpdatedAt`-descending ordering
- [x] The backends needing a live server (MongoDB, RavenDB, ElasticSearch, CosmosDB) follow this repo's
      existing live-suite convention — gated, and **`BIRKO_REQUIRE_LIVE` promotes a skip to a failure**.
      ⚠ CLAUDE.md § TASK-259/266 record that setting that variable across a suite whose server is down
      reads as signal when it is not; stand the container up rather than reading the skips
- [x] ⚠ **Before accepting that a backend needs a live server, try rendering its query offline.**
      § TASK-309 measured that CosmosDB renders query SQL with no account and no network
      (`ToQueryDefinition().QueryText` off a container built from an unreachable connection string), and
      § TASK-218 that RavenDB builds RQL from an uninitialised `DocumentStore`. A suite that skips
      offline when it did not have to is a suite that never runs
- [x] The two-workflow case is covered on **every** backend, not only JSON: two workflows with different
      `TData` sharing one table/collection, asserting that `FindByState`/`FindByStatus` return only the
      named workflow's rows and that a cross-workflow `SaveAsync` is refused with the foreign row intact
- [x] ⚠ Each backend's **filter translation** is asserted, not assumed. TASK-315's scoped predicate is
      `m.WorkflowName == workflowName && m.CurrentState == state`, handed to each driver's own
      translator; § Conventions records several cases where a driver silently widened or dropped a
      conjunct (MongoDB's `$nin: []`, RavenDB emitting no `where`, Cosmos's `root["x"] = null`). The
      assertion is the rows returned, never that no exception was thrown
- [x] Where a new suite makes TASK-315's source scan redundant for a given backend, the scan is **kept**
      and the reason recorded — it is the only check that fires when a *new* backend is added

## Out of scope

- Changing `IWorkflowInstanceStore` or any backend's behaviour. This is coverage for the contract as it
  now stands after [[TASK-315]]. A defect the new tests find is a fresh finding, filed separately.
- `SaveAsync`'s non-atomic read-then-write upsert and its documented per-backend race characteristics.
  That is specced, deliberate, and a concurrency-hardening task if anyone wants it — not a test gap.
- The other `Birko.Workflow.*` surfaces (`WorkflowEngine`, the builders, the diagram generators), which
  do have tests in `Birko.Workflow.Tests`.

## Human test plan

N/A — fully covered by automated tests. The change is tests only; there is nothing for a person to look at. The
live bring-up is written down where it runs: `.github/workflows/live-tests.yml` (SQL, MongoDB, RavenDB and Cosmos DB
jobs), and locally the `birko-live-*` containers with the same variables.

## Outcome (2026-12-01)

**One contract, seven bindings.** `tests/Shared/WorkflowInstanceStoreContract/WorkflowInstanceStoreContract.cs`
holds 10 facts, each asserting rows read back (the persisted row through the backend's own store, past
`ToInstance<T>`): insert, update (one row, new state, status, payload and history), load hit and miss, delete hit
(only that row) and miss, `FindByState` / `FindByStatus` / `FindByWorkflowName` with filter, `limit` and `UpdatedAt`
descending (re-saving the oldest moves it to the front), two workflows with different `TData` in one table, and the
refused cross-workflow save (row unchanged, nothing created). Bindings: JSON, XML, SQLite offline; PostgreSQL, MySQL,
SQL Server (`LiveDatabase`), MongoDB, RavenDB, Cosmos DB, Elasticsearch gated by the repo's `LiveGate` convention.

**Offline rendering (criterion 3).** Both stores build their query where a test cannot reach it offline (Cosmos's
`BuildQuery` is private; RavenDB's runs in a session that initialises against the server). So the offline check is a
two-link chain. TASK-315's source scan (`WorkflowInstanceOwnershipTests`) fails unless each store's source holds the
exact scoped predicate text. `RavenWorkflowInstanceQueryRenderingTests` (exact RQL, off a `DocumentStore` at a dead
port) and `CosmosWorkflowInstanceQueryRenderingTests` (both conjuncts, no account) fail unless that text, through the
rewriter the store uses, renders with both conjuncts. The order is not rendered offline, because each store applies it
on its own path; the live contract asserts it. MongoDB has no offline rendering: its live contract runs in the existing
MongoDB CI job. Corrected after the close-gate review, which found the first version also rendered an ORDER BY that
the test itself had added, and whose docs claimed the store's own query was rendered.

**Measured.**
- Offline: JSON 26/26, XML 18/18, SQL 52/52 (SQLite runs all 10 contract facts, the 30 server facts skip with
  output), MongoDB 18/18, RavenDB 21/21, Cosmos DB 21/21, Elasticsearch 19/19, `Birko.Workflow.Tests` 48/48.
- Live with `BIRKO_REQUIRE_LIVE=1` (local `birko-live-*` containers): SQL 52/52 (PostgreSQL, MySQL, SQL Server,
  SQLite), MongoDB 18/18, RavenDB 21/21, Elasticsearch 19/19 (no `birko446*` index left behind), Cosmos DB 21/21. No
  defect found.

**Close-gate review (code-review, medium), 9 findings.** Fixed: the rendering claim above, and the ORDER BY the test
added; one store (one client) per fact in the MongoDB, RavenDB and Cosmos DB bindings instead of one per call; the MongoDB
binding reads `BIRKO_MONGO_PORT`; Elasticsearch teardown deletes its indices by name and checks the status (a wildcard
DELETE is refused by default from 8.0); Cosmos teardown no longer creates a database in order to delete it; these
counts. Not changed: the SQL "gate before the server" nit, because with the host set the gate passes anyway, and with it
unset no server is touched. Also not changed: the reported Cosmos `UpdatedAt` string ordering, which TASK-902's
`CosmosDateTimeOrder` already corrects on this read path.
- **Proven to fail:** with the `WorkflowName` conjunct dropped from SQL's `FindByState`, the two-workflow fact went red
  on all four SQL providers (48/52). With it dropped from MongoDB's `FindByStatus`, the same fact went red (17/18).
  With `RequireSameWorkflow` commented out of the XML store, the refused-save fact went red (17/18). All three were
  reverted.

**CI.** `live-tests.yml` now runs `Birko.Workflow.SQL.Tests` in the SQL job, `Birko.Workflow.RavenDB.Tests` in the
RavenDB job and `Birko.Workflow.CosmosDB.Tests` in the Cosmos DB job (MongoDB's was already there). Elasticsearch has
no live CI job, for this suite or any other (`BIRKO_ES_URL` is local only). That gap is the repo's, not this task's: [[TASK-1031]].

**Source scan kept** (`WorkflowInstanceOwnershipTests`), with the reason in its doc comment: the contract runs only
for a backend someone bound, so an eighth backend is caught by the scan alone.

**Found in passing:** `SqlWorkflowInstanceStore`'s settings constructor takes `SqlSettings`, which `SqLiteSettings`
is not, so SQLite reaches the store only through the store constructor. The bindings use that constructor. Filed as [[TASK-1032]], which asks whether one store over `IStoreFactory` replaces the seven.

## Implementation plan

Drafted 2026-12-01 at pick (the default; nobody grilled it).

**Shape: one contract, seven bindings.** The seven stores are the same 100 lines over different drivers, so the
contract is written once and every backend runs all of it; a per-backend hand-written suite would drift exactly as
the stores' own guards did before TASK-315's source scan.

1. `tests/Shared/WorkflowInstanceStoreContract/WorkflowInstanceStoreContract.cs` — abstract xUnit class, linked into
   each backend's test project (the `tests/Shared/OAuthServerStores` pattern). Abstract members: `StoreFor<T>()`,
   `RawWorkflowNameAsync(Guid)` (the persisted row's `WorkflowName`, read past `ToInstance<T>`, as the JSON suite
   does), `Ready()` (gate; `true` offline), and a virtual `SettleAsync()` hook for read-after-write lag (Elasticsearch
   refresh; RavenDB waits for non-stale indexes; no-op elsewhere). Facts, every one asserting rows read back:
   - `SaveAsync` insert then update (state, status, data, history changed; one row; `LoadAsync` returns the update)
   - `LoadAsync` hit and miss (`null`); `DeleteAsync` hit (row gone) and miss (no throw, other rows intact)
   - `FindByState` / `FindByStatus` / `FindByWorkflowName`: matching rows only, `limit` honoured, newest `UpdatedAt`
     first (saves spaced so `UpdatedAt` differs on every provider's precision; the order asserted is the reverse of
     insertion, then changed by re-saving the oldest)
   - two workflows with different `TData` in one table: each `Find*` returns only its own workflow's rows, with
     non-default payloads; a cross-workflow `SaveAsync` throws `WorkflowInstanceOwnershipException` and the foreign
     row's name, state and payload are unchanged
2. **Bindings**, each a sealed subclass in its backend's test project:
   - JSON, XML — temp directory (`TestTempDirectory`), offline.
   - SQL — SQLite offline (temp file); PostgreSQL, MySQL, SQL Server live via `LiveDatabase.Name(...)` and
     `LiveDatabase.props`, the `Task158LockProviderLiveTests` pattern. Adds the four provider `.projitems` imports.
   - MongoDB (`BIRKO_MONGO_HOST`), RavenDB (`BIRKO_RAVEN_URL`), Cosmos DB (`BIRKO_COSMOS_CONNECTION` +
     `_CONNECTION_MODE`), Elasticsearch (`BIRKO_ES_URL`) — gated, skip-with-output, `BIRKO_REQUIRE_LIVE` fails. A
     fresh database / collection / index name per test class, dropped in `Dispose`.
   - Elasticsearch's existing `ElasticSearchWorkflowInstanceStoreLiveTests` stays (it pins the keyword-field
     defect, TASK-613); the contract binding sits beside it.
3. **Offline rendering (criterion 3).** For RavenDB and Cosmos DB, render each store query offline as TASK-218 /
   TASK-309 did and assert both conjuncts and the `UpdatedAt DESC` ordering are in the rendered text, so the
   filter translation is checked on every `dotnet test` and not only on the live job. MongoDB: render the filter
   with the driver's serializer offline if the store exposes the translation; otherwise live-only, recorded why.
4. **CI.** `live-tests.yml`: add `Birko.Workflow.SQL.Tests` to the SQL job, `Birko.Workflow.RavenDB.Tests` to the
   RavenDB job, `Birko.Workflow.CosmosDB.Tests` to the CosmosDB job (MongoDB's is already there). Elasticsearch has
   no live job; record that rather than build one here (→ spawn if wanted).
5. **Source scan kept.** `WorkflowInstanceOwnershipTests`'s cross-backend scan stays; add a comment there that the
   contract now exercises all seven and the scan remains the only check that fires for an eighth backend.
6. Run: every workflow test project offline; then the live suites on Docker (PG, MySQL, MSSQL, Mongo, Raven,
   Cosmos, ES) with `BIRKO_REQUIRE_LIVE=1`, counting tests run, not skipped. Prove the contract can fail: drop the
   `WorkflowName` conjunct from one store's `FindByState` locally and see the two-workflow fact go red, then revert.
7. A defect the suites find is filed with `/tasks spawn`, not fixed here (Out of scope).

Human test plan: expected `N/A` — fully automated; the live bring-up is the CI workflow's, written down there.
