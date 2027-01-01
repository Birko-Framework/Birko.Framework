---
id: TASK-1179
parent: STORY-042
status: todo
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

- [ ] Tenant sync runs through `TenantSyncProvider` over the real `AsyncSyncKnowledgeStore` on a factory (InMemory and
      SQLite, plus one live backend in CI)
- [ ] Knowledge written for tenant A is neither read nor changed by a sync run for tenant B (same scope name), and each
      tenant's "last sync time" is its own
- [ ] The same entity and scope synced twice for one tenant leaves one knowledge row for that tenant
- [ ] Each test red when tenant scoping is removed where it is applied

## Human test plan

N/A — headless, covered by automated tests.
