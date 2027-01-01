---
id: TASK-1179
parent: STORY-042
status: done
priority: P3
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: [CR-M165]
---

# Tenant sync over the real sync knowledge store: one tenant never sees another's knowledge

## Context

Raised re-checking STORY-042 (2027-01-01) and asked for by the user. CR-M165 wanted tests locking in two fixed bugs of the
old RavenDB sync store: CR-C19 (a tenant filter that could never match) and CR-C20 (an async delete on the wrong
overload), plus an idempotent upsert. TASK-1041 (2026-12-02) replaced every per-backend sync store with one
`AsyncSyncKnowledgeStore` over `IStoreFactory`.

- The idempotent case is covered by `SyncKnowledgeStoreContractTests` ("A second run updates the knowledge the first run
  created") on InMemory, SQLite and JSON.
- **Tenancy is not.** `AsyncSyncKnowledgeStore` has no tenant handling of its own; `TenantSyncProvider` and
  `TenantSyncQueue` carry it, and `Birko.Data.Sync.Tenant.Tests` exercises them only against a test double
  (`TestKnowledgeStore`).

## Acceptance criteria

- [x] Tenant sync runs through `TenantSyncProvider` over the real `AsyncSyncKnowledgeStore` on a factory (InMemory and
      SQLite, plus one live backend in CI)
- [x] Knowledge written for tenant A is neither read nor changed by a sync run for tenant B (same scope name), and each
      tenant's "last sync time" is its own
- [x] The same entity and scope synced twice for one tenant leaves one knowledge row for that tenant
- [x] Each test red when tenant scoping is removed where it is applied

## Outcome (2027-01-01) — proven on the real store; no defect, no production change

**What was missing.** Tenant sync had only ever run against a test double (`TestKnowledgeStore`). Now
`TenantSyncProvider` runs over the real `AsyncSyncKnowledgeStore` on a store factory (`Task1179TenantSyncTests` in
`Birko.Data.Sync.StoreFactory.Tests`), on InMemory and SQLite offline, and PostgreSQL live. The PostgreSQL class name
carries "PostgreSql", so CI's SQL live job runs it.

**What it shows.** The test reads the stored knowledge rows directly. Two tenants sync the same scope name:
- each sees an initial sync;
- each tenant's entity rows hold only its own entity;
- tenant B's run leaves tenant A's rows and last-sync time exactly as they were.

The same entity synced twice for one tenant keeps one knowledge row.

**Proof.** With the provider's `TenantScope` returning the scope unqualified, the isolation test fails on all three
backends. The one-row test still passes, because it is about de-duplication, not tenants: a **contract pin, not
evidence**, recorded so.

**Learned on the way, not a defect.** My first version found no knowledge at all. An initial sync only downloads
(SH-M053, deliberate), so local-only notes had nothing to bring down. The fake store hid that, by pretending a previous
sync. The real store also writes a scope-level last-sync marker row with an empty `EntityGuid`, beside the entity rows;
the test reads the two separately.

Regression: `Birko.Data.Sync.StoreFactory.Tests` 86 of 86, `Birko.Data.Sync.Tenant.Tests` 43 of 43; PostgreSQL pair
green live.

**Human test plan:** N/A — covered by automated and live tests.

## Human test plan

N/A — headless, covered by automated tests.

Convention gate skipped: test-only change (a new test class and two test-project imports) plus the task file; no production code changed
