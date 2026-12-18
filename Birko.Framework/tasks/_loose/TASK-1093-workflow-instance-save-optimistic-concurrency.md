---
id: TASK-1093
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-16
depends-on: []
blocks: []
related: [TASK-172]
spawned-from: TASK-172
pr: null
github-issue: null
jira-key: null
---

# Two requests firing one workflow instance both save, and the second overwrites the first

## Context

Spawned from [[TASK-172]] (SH-M419), by the user's decision on 2026-12-16. TASK-172 serialized `FireAsync` between
independent callers on **one `WorkflowInstance` object**. Measured there: `FactoryWorkflowInstanceStore.LoadAsync` builds
a new object on every load, so two requests that each load the same instance, fire and save hold two objects. The lock
never sees them; their race is in the store. `SaveAsync` is a read-then-write upsert with no version check (the spec
says so), so the second save silently overwrites the first one's state and history.

No consumer fires workflows today: Symbio registers the engine and defines none. This is the gap to close before one
does, not a live defect.

## Decisions (the user's, 2026-12-17)

- **A version number.** `WorkflowInstanceModel.Version` (a `long` column); the instance carries the version it was loaded
  or last saved with (`WorkflowInstance.Version`, 0 = never saved). `SaveAsync` writes only while the stored row still has
  that version, bumping it, through the framework's compare-and-set `IAsyncConditionalUpdateStore.UpdateIfAsync` (SQL,
  MongoDB, RavenDB, Cosmos DB, Elasticsearch, InMemory, as the OAuth and outbox stores use it). A stale save throws a new
  `WorkflowConcurrencyException` (instance id, expected version, stored version) and writes nothing. Rejected:
  comparing `UpdatedAt` (each backend keeps a different timestamp precision); leaving it to callers.
- **JSON and XML:** the same check under a per-instance lock, atomic within the process (file stores are single-process);
  documented as such. Rejected: refusing them (breaks file-based apps).
- **Exception only, no rerun helper.** The caller answers 409 or reloads, fires again and saves; the docs give the recipe
  and warn that a rerun runs the trigger's actions again. A helper waits for a consumer that needs one.
- Measured: no consumer has a `__WorkflowInstances` table (Symbio registers the engine only; the Sandbox fires in
  memory). An existing SQL table does not gain the column on its own: schema-ensure is create-only, so the host runs
  `EnsureColumns` (back-fills 0) or a migration. Documented as breaking for such a table.

## Acceptance criteria

- [x] Decide the mechanism with the user: a version (or `UpdatedAt`) check on `SaveAsync` that refuses a stale save
      with a typed exception, or another shape
- [x] A save of an instance loaded before another save of the same instance is refused, not applied, on every backend
      the contract suite runs (Cosmos DB in CI: see Outcome)
- [x] The workflow spec's "Save is a non-atomic read-then-write upsert" requirement is regenerated

## Human test plan

N/A — fully covered by automated tests: a store contract, asserted on every backend by the store contract suite.

## Decisions (continued, 2026-12-18)

- **Rerun:** exception only, no `FireAndSaveAsync` helper (the user's decision); the recipe and the repeated-actions
  caveat are in `docs/workflow.md` and the exception's docs.
- **Units of work:** "do it properly", as a new task that then lifts the limit (the user's decision): TASK-1096 adds a
  commit-time precondition (RavenDB change vector, Cosmos `IfMatchEtag`, Elasticsearch `if_seq_no`) to `UpdateIfAsync`
  inside a RavenDB, Cosmos DB or Elasticsearch unit of work. Until then a save over a stored instance there is refused
  (`InvalidOperationException`); a first save is a plain create and works.

## Outcome

A workflow instance now carries a version (`WorkflowInstance.Version`, 0 when never saved; `Restore(..., version)`;
`SetStoredVersion` for store implementations), and the stored model a nullable `Version` column. `SaveAsync` writes only
while the stored row still has the copy's version, and bumps it; otherwise it throws `WorkflowConcurrencyException`
(`ExpectedVersion`, `StoredVersion`) and writes nothing. Over a stored row it is one `IAsyncConditionalUpdateStore.UpdateIfAsync`
by id (SQL, MongoDB, RavenDB, Cosmos DB, Elasticsearch, InMemory); JSON and XML do read, check and write under a striped
per-instance lock that deletes take too (atomic for one store object in one process). A copy saved before whose row is gone
is refused, not recreated. A lost race to create a new instance surfaces as the same exception (even when the read-back
fails in an aborted PostgreSQL transaction). A row with no version (an added SQL column; a MongoDB document without the
field) reads and saves as version 0. The version is recorded on the instance as soon as the write lands.

Breaking (no consumer affected, measured): a `Restore` without its version cannot overwrite a stored row; an existing
`__WorkflowInstances` SQL table fails until the host runs `EnsureColumns`.

Tests: 7 contract facts on all eleven backends (version bump, stale copy refused, deleted copy refused, eight concurrent
saves of one version, eight concurrent first saves, a row with no version), the legacy SQLite table upgraded with
`EnsureColumns`, a RavenDB unit-of-work fact, and the instance's version members. **165/165 on ten backends** (InMemory,
JSON, XML, SQLite, live PostgreSQL, MySQL, SQL Server, MongoDB, RavenDB, Elasticsearch); Birko.Workflow.Tests 81/81.
**Cosmos DB partly verified:** the emulator times out creating a container in the tests' setup (503, measured: also on a
test this change does not touch, alone or in a run), so 7 of its facts ran — including eight concurrent saves of one
version, exactly one applied — and 8 failed in setup before their body. Cosmos decides the condition in memory on the
read document with an ETag precondition, as RavenDB and Elasticsearch, which pass. **CI's live run after the push (2026-12-18, run
50270119978) ran the Cosmos DB workflow suite in full: 16/16**, so Cosmos DB is verified there.

Split (revert `FactoryWorkflowInstanceStore.cs` to HEAD, ten backends): **61 of 164 fail** — the six new contract facts on
each backend and the legacy table's save; the other 103 are contract pins (ownership, lookups, ordering, deletes).

Merge gate, correctness: pass 1, 5 findings: TASK-1093's three fixed (MongoDB documents without the field: nullable
version matched as null-or-0; version recorded before the refresh; Elasticsearch: decide by the conditional write, not a
search); two against TASK-1094 filed as TASK-1095. Pass 2, 7: duplicate create translated; explaining read by id; units of
work decided by the user (TASK-1096); `Restore` and the SQL column recorded as breaking; the file store's cache-before-write
filed as TASK-1097; the JSON guarantee narrowed to one store object. Pass 3, 4 fixed: a first save inside a RavenDB/Cosmos
unit of work is a plain create; a fresh model written, never the cached one; an aborted transaction's read-back; deletes
take the stripe. Pass 4, 3: the stripe array moved to a non-generic holder (one per process, not one per `TData`);
documented rather than built, with the reasons: after a rolled-back transaction the copy is ahead of the store (its state,
data and history too, not only the version), so it is reloaded and a save of it is refused, never applied — an on-commit
hook in every backend was the stricter option, rejected because the copy's other fields are just as provisional; a
version-less legacy row deleted between its load and its first save is recreated (it reads as 0, like a new instance) —
a "was loaded" flag on the public instance was rejected for a one-time case no consumer has. Not covered by a dedicated test: the aborted-transaction read-back (needs a create race inside a PostgreSQL
transaction).

## Progress log

- 2026-12-17 decided with the user (above); measured the consumers and the schema-ensure path
- 2026-12-17/18 implemented; three review passes (findings above); TASK-1095, TASK-1096, TASK-1097 filed; spec workflow-state-machine, docs/workflow.md and the store's CLAUDE.md updated; Recent Updates entry
- 2026-12-18 pushed with CI: build-and-test and live-tests green; Cosmos DB workflow suite 16/16 in CI
