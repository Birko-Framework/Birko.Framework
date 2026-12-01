---
id: TASK-127
# parent deliberately null: a ticket in _loose/ that declares a parent renders in two places on the
# dashboard. Related to EPIC-017 in substance; see the body. Same convention as TASK-059 and TASK-106.
parent: null
feature: null
status: done
priority: P2
assignee: human
created: 2026-07-31
depends-on: []
blocks: []
# [] deliberately: acceptance here is a DECISION, so /fix-next must not rank it
#    (its step 1 excludes decision tasks — they need the user and cannot run unattended).
findings: []
related: [TASK-114, TASK-115]
pr: null
github-issue: null
jira-key: null
---

# Decide what `WithAllTenants` means when a tenant is also in scope

**This is a decision, not an implementation.** Filed in `_loose` alongside [[TASK-059]] / [[TASK-106]]
because it settles the semantics of a public API across reads *and* writes — larger than the defect that
surfaced it ([[TASK-114]]), and it cannot be answered by reading the code, because the code currently
answers it two different ways.

Substantively it belongs to **EPIC-017** (tenant-isolation hardening), but `parent` is left null on purpose:
a ticket in `_loose/` that declares a parent renders in two places on the dashboard. [[TASK-059]] and
[[TASK-106]] were cleared to match this convention on 2026-08-01, so all three now agree. Move them under
their epic directories together if that is ever reversed.

## Context

Surfaced while fixing [[TASK-114]] and deliberately left as found, because resolving it changes behaviour
rather than fixing a defect.

`Birko.Data.Tenant` has an explicit all-tenants (admin) scope. Inside it, with a tenant **also** set:

- **Reads widen.** `TenantFilter` computes
  `IsAllTenantsScope ? (Guid?)null : CurrentTenantGuid`, so an active all-tenants scope drops the tenant
  predicate even when `HasTenant` is true. This is deliberate and documented — otherwise
  `WithAllTenants(...)` would silently keep scoping reads to the ambient tenant.
- **Item-level writes do not widen.** `BelongsToCurrentTenant` only consults `IsAllTenantsScope` in its
  `!HasTenant` branch. With a tenant set it compares against `CurrentTenantGuid` regardless of the scope.

So inside `WithAllTenants` with an ambient tenant, you can **read** every tenant's rows and then be refused
when you write one back.

The `TenantFilter` XML comment asserts the opposite of what the code does:

> Only the read/count/filter-write path flows through here; the write-authorization guards
> (`BelongsToCurrentTenant` / `SetTenantGuidIfNeeded`) **already special-case all-tenants scope**.

They special-case it only when no tenant is set. `docs/specs/tenant-isolation.md` records the contradiction
as a scenario ("All-tenants scope does not widen item writes when a tenant is set") rather than picking a
side — per the specs rule that where code and its own documentation disagree, the *disagreement* is the
finding.

## The decision

Which is the intended contract?

1. **`WithAllTenants` widens reads only** (today's behaviour). Admin code can survey across tenants but must
   enter the target tenant to write. Safer; the read/write asymmetry is surprising and must then be
   documented deliberately, and the misleading comment fixed.
2. **`WithAllTenants` widens reads and writes** (what the comment claims). Consistent and matches
   "operate across tenants on purpose", but it turns an ambient-tenant + admin-scope combination into a
   cross-tenant write capability — and that combination arises in request-scoped code where the ambient
   tenant came from a header or claim.
3. **`WithAllTenants` with an ambient tenant is an error.** Forces the caller to be explicit. Cleanest
   semantics, most disruptive: it breaks any consumer relying on today's read-widening from inside a
   request scope.

Whichever is chosen, `PreserveStoredTenant` (added by [[TASK-114]]) follows it — it currently skips
re-home protection inside an all-tenants scope on the assumption that cross-tenant writes are intentional
there. Under option (1) that assumption is wrong and should be revisited.

## What to produce

- The chosen option, with reasoning, recorded here
- Whether it is a breaking change for consumers, and which
- Follow-up implementation task(s) if the answer is not (1)
- Either way: fix the `TenantFilter` comment (both wrappers) so it stops asserting something untrue, and
  re-run `/specs regen tenant-isolation` so the scenario records a decision rather than a contradiction

## Decision (2026-10-15, the user): option 1, `WithAllTenants` widens reads only

With a tenant in scope, an all-tenants scope widens reads, and item writes stay checked against the ambient tenant.
With no tenant in scope (background jobs) writes widen as before. Reasoning: it is today's behaviour, so nothing breaks
(measured in Symbio: its nine jobs run with no tenant set, `MediaEndpoints` reads only, and `DashboardLayoutService` uses
the scope only when no tenant exists), and it keeps an ambient tenant from a header or claim plus an admin scope from
becoming a cross-tenant write capability inside a request.

**Not breaking** for any consumer. Follow-up, no new task needed (it is the SH-M338 work this task owns):
- fix the `TenantFilter` comment in both wrappers, which claims writes widen too;
- `PreserveStoredTenant` (TASK-114) skips re-home protection inside an all-tenants scope on the assumption that
  cross-tenant writes are intended there: under this decision that holds only with no tenant set, so keep the protection
  when a tenant is in scope;
- regenerate `tenant-isolation` so the scenario records the decision (batched with the other regens).

**Considered and deferred (2026-10-15, with the user): an explicit `WithAllTenantsWithWrite` opt-in.** Additive and
not hard (four `ITenantContext` overloads with default bodies, a three-state scope in `TenantContext`, ~10 write
checks in the two wrapper pairs, a `PreserveStoredTenant` rule), but no caller needs it, and the need is already met
more safely: admin code that writes into another tenant nests `WithTenant(target, ...)` inside `WithAllTenants`, so
each write is checked and stamped against a named tenant. It would also have to answer what option 1 avoids (may it
re-home a row, which tenant a create is stamped with, whether it is allowed inside a request). Adding it later is not
breaking; removing it would be. Document the nested `WithTenant` idiom where the decision is documented.

## Decision, clarified (2026-12-01, the user): filtered writes follow item writes

Found while implementing. The 2026-10-15 text names *item* writes, but the bulk wrappers' filtered
`Update(filter, action)`, `Update(filter, PropertyUpdate)` and `Delete(filter)` built their scope with `TenantFilter`,
the read filter. So inside `WithAllTenants` with a tenant set, they reached every tenant. The user first chose to scope
them to the ambient tenant. After the close-gate review showed that `Count(x)` and `Delete(x)` in one block would then
disagree (every tenant counted, one deleted, success reported), the user chose to **refuse** them there instead
(2026-12-01). Not breaking, measured: every Symbio `WithAllTenants` caller outside `MediaEndpoints` is a background job
with no tenant set (unchanged), and `MediaEndpoints` only reads.

## Outcome (2026-12-01)

- `PreserveStoredTenant` (both wrappers) skips only when no tenant is set, so with a tenant set an owner cannot re-home
  a row inside `WithAllTenants`.
- New `TenantWriteFilter(operation, filter)` (both wrappers): inside `WithAllTenants` with a tenant set it throws the
  new `AmbiguousTenantWriteException` (`InvalidOperationException`; `Operation`, `EntityType`, `AmbientTenantGuid`; the
  message names nesting `WithTenant`). Otherwise it is `TenantFilter`, so an override of `TenantFilter` still applies.
  The six filtered writes in `TenantBulkStoreWrapper` / `AsyncTenantBulkStoreWrapper` use it.
- Docs that said otherwise now match: the `TenantFilter` comment and the `SetTenantGuidIfNeeded` summary in both
  wrappers, `NestedTenantScopeTests`' BASELINE tests (renamed as decided behaviour), and `TenantSyncProvider`'s
  cross-tenant idiom (with tenant-wrapped stores, set the tenant with `WithTenantAsync(u, …)`).
- The nested `WithTenant`-inside-`WithAllTenants` idiom is documented on `ITenantContext.WithAllTenants`, in
  `Birko.Data.Tenant/CLAUDE.md`, and in `CLAUDE.md` § Recent Updates (which was over budget, so TASK-1002's entry rolled
  into CHANGELOG.md).
- Tests (`TenantWriteGuardStoredRowTests`):
  - Red before the change: 4 re-home tests (sync, async, bulk, async bulk).
  - Refusal tests (Permissive and Strict, async; every filtered operation; no row touched) proven red by removing the
    throw.
  - Pins of behaviour that stays: reads widen; a foreign row is still refused; the nested idiom writes into the target
    tenant, item and filtered; with no tenant, a row can be moved and filtered writes span every tenant.
  - `Birko.Data.Tenant.Tests` passes 116/116. The suites of every importer pass: Composition, SQL, SQL.Caching,
    SQL.ViewModel, Sync.Tenant, Sync.RavenDB (live, after restarting a stopped RavenDB container), EventBus.Tenant,
    Security.AspNetCore, Security.Grants.
- Close-gate review (code-review, medium), 8 findings:
  - Fixed: the narrowing (now a refusal, the user's call); the bypassed `TenantFilter` override (gone with the
    narrowing); the stale sync-provider docs; the BASELINE tests; the `SetTenantGuidIfNeeded` summaries.
  - Kept: a re-home attempt is silently undone rather than refused, as TASK-114 designed it everywhere else (its tests
    pin the silent restore). One rule in and out of the scope.
  - Superseded: the async filtered-write test gap, since those tests now assert refusal.
  - Filed: the pre-existing `Operation == "read"` on a Strict filtered-write refusal, as [[TASK-1034]].
- Still open: `/specs regen tenant-isolation`, so the spec's "does not widen item writes" scenario records this
  decision rather than a contradiction. Batched with the other regens, as the 2026-10-15 decision said.

## Not to be picked up by `/fix-next`

Acceptance is "decide X", so it cannot run unattended — same class as [[TASK-059]], [[TASK-106]],
[[TASK-119]]. It should surface in the closing report of a `/fix-next` run, not be selected by one.
