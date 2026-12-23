---
id: TASK-1034
parent: EPIC-014
feature: FEATURE-014
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: [CR-L419]
pr: null
github-issue: null
jira-key: null
---

# A Strict refusal of a filtered update or delete reports `Operation == "read"`

## Context

Found by [[TASK-127]]'s close-gate code review (2026-12-01, its finding 8, pre-existing; filed as CR-L419, continuing EPIC-014's CR series at low severity). In
`TenantIsolationMode.Strict` with no tenant and no all-tenants scope, the bulk wrappers' filtered
`Update(filter, …)` / `Delete(filter)` reach `EnsureTenantForStrict` through `TenantWriteFilter` → `TenantFilter`, and
`EnsureTenantForStrict` hard-codes `"read"` as the operation. So `Delete(x => x.Old)` throws
`TenantScopeRequiredException` with `Operation == "read"`, and a host that logs or maps by operation reports a read
for a delete. Same in `TenantStoreWrapper` and `AsyncTenantStoreWrapper`.

## Acceptance criteria

- [x] A Strict refusal of a filtered update reports `Operation == "update"`, of a filtered delete `"delete"`, sync and
      async; a read or count still reports `"read"`
- [x] A test per operation, seen red first
- [x] `TenantFilter`'s signature (a protected virtual seam consumers may override) is unchanged, or the change is
      recorded as breaking in `CLAUDE.md` § Recent Updates

## Out of scope

- The message wording, which `TenantScopeRequiredException` keeps stable on purpose.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Drafted 2026-12-02 at pick: `TenantWriteFilter` already knows the operation. It runs the strict check under that name
before delegating to `TenantFilter`, whose own check then passes. `EnsureTenantForStrict` gains an optional `operation`
(default `"read"`), and `TenantFilter`'s signature is unchanged.

## Outcome (2026-12-02)

- `TenantStoreWrapper` / `AsyncTenantStoreWrapper`:
  - `TenantWriteFilter(operation, filter)` calls `EnsureTenantForStrict(operation)` first.
  - `EnsureTenantForStrict(string operation = "read")` names the operation it is given. Existing callers compile
    unchanged.
  - `TenantFilter` is untouched, so no Recent Updates entry is needed. The `Operation` list is noted in
    `Birko.Data.Tenant/CLAUDE.md`.
- Tests: `Task1034StrictOperationTests` (3). Covered: a filtered update via `PropertyUpdate` and via `Action`, and a
  filtered delete, sync and async; a count and a read still say `"read"`. Red first: both write tests reported
  `"read"`.
- Green: Tenant 119. Every suite importing Birko.Data.Tenant also passes: Composition 28, SQL.Caching 43, SQL 1284,
  SQL.ViewModel 20, Sync.RavenDB 5, Sync.Tenant 41, EventBus.Tenant 26, Security.AspNetCore 199, Security.Grants 187.
  Symbio.Birko builds.
