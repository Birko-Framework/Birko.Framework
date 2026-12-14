---
area: tenant-isolation
generated-at: 6f385ccaa322b953d1177eedee604ce53fa1b3ef
generated-on: 2026-12-14
sources:
  - ../Birko.Data.Sync.Tenant/Models/TenantSyncOptions.cs
  - ../Birko.Data.Sync.Tenant/Models/TenantSyncResult.cs
  - ../Birko.Data.Sync.Tenant/Providers/TenantSyncProvider.cs
  - ../Birko.Data.Sync.Tenant/TenantSyncQueue.cs
  - ../Birko.Data.Tenant/Filters/ModelByTenant.cs
  - ../Birko.Data.Tenant/Middleware/ResolvedTenant.cs
  - ../Birko.Data.Tenant/Middleware/ServiceCollectionExtensions.cs
  - ../Birko.Data.Tenant/Middleware/TenantMiddleware.cs
  - ../Birko.Data.Tenant/Models/ITenant.cs
  - ../Birko.Data.Tenant/Models/ITenantContext.cs
  - ../Birko.Data.Tenant/Models/TenantContext.cs
  - ../Birko.Data.Tenant/Models/TenantIsolationMode.cs
  - ../Birko.Data.Tenant/Repositories/RepositoryServiceCollectionExtensions.cs
  - ../Birko.Data.Tenant/Stores/AmbiguousTenantWriteException.cs
  - ../Birko.Data.Tenant/Stores/AsyncTenantBulkStoreWrapper.cs
  - ../Birko.Data.Tenant/Stores/AsyncTenantStoreWrapper.cs
  - ../Birko.Data.Tenant/Stores/TenantBulkStoreWrapper.cs
  - ../Birko.Data.Tenant/Stores/TenantMismatchException.cs
  - ../Birko.Data.Tenant/Stores/TenantScopeRequiredException.cs
  - ../Birko.Data.Tenant/Stores/TenantStoreExtensions.cs
  - ../Birko.Data.Tenant/Stores/TenantStoreWrapper.cs
  - ../Birko.EventBus.Tenant/Extensions/EventTenantScopeServiceCollectionExtensions.cs
  - ../Birko.EventBus.Tenant/Extensions/TenantContextWiringCheck.cs
  - ../Birko.EventBus.Tenant/TenantEventEnricher.cs
  - ../Birko.EventBus.Tenant/TenantEventScopeAccessor.cs
  - ../Birko.Security.AspNetCore/Extensions/TenantHeaderGuardExtensions.cs
  - ../Birko.Security.AspNetCore/Extensions/TenantHeaderGuardStartupCheck.cs
  - ../Birko.Security.AspNetCore/Tenant/HeaderTenantResolver.cs
  - ../Birko.Security.AspNetCore/Tenant/ITenantResolver.cs
  - ../Birko.Security.AspNetCore/Tenant/SubdomainTenantResolver.cs
  - ../Birko.Security.AspNetCore/Tenant/TenantContextAdapter.cs
  - ../Birko.Security.AspNetCore/Tenant/TenantHeaderClaimGuardMiddleware.cs
  - ../Birko.Security.AspNetCore/Tenant/TenantMiddleware.cs
# source-commits: omitted — every source is inside this repo, so `generated-at` covers them (regen step 5c).
shaped-by: [FEATURE-014]
# Evidence pass ran 2026-10-21 (TASK-696) over 376 feature-linked tasks: 117 resolved, 259 did not —
# polyrepo-era `pr:` shas the history import rewrote, or no reachable commit whose subject leads with the
# task id; 1 commit leads with the id of a task the state gate refuses. Earlier entries kept append-only.
# 2026-12-01 (TASK-127 regen): the tasks that touched these sources since (TASK-708, 829, 138, 226, 127) add
# nothing: only TASK-226 is feature-linked, to FEATURE-014, already listed.
shaped-by-derived: true
shaped-by-unresolved: 259
---
# Multi-tenant isolation across stores, HTTP and events

## Purpose

This capability keeps one tenant's data out of another tenant's reach. A tenant identity is carried
in an ambient, per-async-flow context; store wrappers then compose that identity into every read as
a predicate and check it on every write. Around that core sit the entry points that populate the
context — two independent ASP.NET Core middleware families (one in `Birko.Data.Tenant`, one in
`Birko.Security.AspNetCore`), a guard that refuses a tenant header disagreeing with the caller's
token, an event-bus bridge that captures the publishing tenant and restores it before background
dispatch, and a tenant-scoped data-sync provider. Anything that persists or reads a model
implementing `ITenant` depends on this capability; so does any host that wants a missing tenant to
be a `400` and a wrong tenant to be a `403` instead of both being a `500`.

## Regen provenance

Regen at `48d89611` produced **no behavioural change**. The only source commit since the `4b5bf7e6` stamp is
`87ba5575` (TASK-650: `ApplyTenantFiltering` refuses a tenant-scoped run whose `TenantGuid` is neither `Guid`
nor `Guid?`), and that commit already updated this spec. `Birko.Security.AspNetCore/Extensions/TenantHeaderGuardStartupCheck.cs`
is newly listed among the sources; its behaviour was already specified under *Header-guard wiring* and was
re-verified against the file.

Scoped regen at `42297ca` for TASK-113 (SH-H050 / SH-H051 / SH-H052), rewriting the three
`TenantSyncProvider` requirements the fix contradicted — tenant resolution, fetch-vs-save scoping, and
knowledge stamping. Every other requirement is verbatim from the previous regen. The harvest read the
`Birko.Data.Sync.Tenant` working tree **before** that repo's fix was committed, so `generated-at` names
this repo's HEAD at the time rather than the commit carrying the behaviour.

Supersedes a full regen at `a62ec94`, which produced **no behavioural change** — every requirement
survived verification against the code unaltered. That in turn superseded a partial regen whose
`generated-at` carried its scope as prose *and* named `10f5611`, a **`Birko.Data.Tenant` sha** rather than
one of this repo's: `git diff 10f5611..HEAD` fails with *unknown revision* here, so the staleness check
could not run on this area at all.

Six files changed in the sibling repos between the previous harvest and this regen, all in
`Birko.Data.Tenant` — `Models/TenantContext.cs`, `Models/ITenantContext.cs`, and the four store wrappers —
carrying SH-H047 (`@10f5611`, item-level writes authorized against the stored row) and SH-H054
(`@595d99b`, `WithTenant` suspends the all-tenants scope). All six were re-read for this regen.
`Birko.EventBus.Tenant`, `Birko.Data.Sync.Tenant` and `Birko.Security.AspNetCore` have no commits since the
originating harvest, so the requirements drawn from them cannot have drifted.

Sibling-repo shas are recorded here rather than in the stamp because this repo cannot resolve them — every
source in this area lives in a sibling repo, so `generated-at` can only ever name this aggregator's HEAD.

## Requirements

### Requirement: Tenant-aware entity contract

The system SHALL treat an entity as tenant-aware when it implements `ITenant`, exposing a
non-nullable `Guid TenantGuid` and a nullable `string? TenantName`, both read/write.

#### Scenario: Store wrapper generic constraint

- **Given** a model type `T`
- **When** `TenantStoreWrapper<TStore, T>` or `AsyncTenantStoreWrapper<TStore, T>` is closed over `T`
- **Then** `T` must satisfy `where T : Birko.Data.Models.AbstractModel, ITenant`, so a model without both a Guid identity and a `TenantGuid` cannot be wrapped

### Requirement: Ambient tenant context backed by AsyncLocal

The system SHALL store the current tenant id, tenant name and all-tenants flag in
`AsyncLocal<T>` fields on a `TenantContext` instance, so the values flow with the async execution
context and are per-instance rather than per-process.

#### Scenario: Setting and reading the tenant

- **Given** a fresh `TenantContext`
- **When** `SetTenant(t, "Acme")` is called
- **Then** `CurrentTenantGuid` returns `t`, `CurrentTenantName` returns `"Acme"`, and `HasTenant` returns true

#### Scenario: Clearing the tenant

- **Given** a `TenantContext` with a tenant set
- **When** `ClearTenant()` is called
- **Then** both `_currentTenantGuid` and `_currentTenantName` are set to null, so `HasTenant` returns false and `CurrentTenantName` returns null

#### Scenario: Two context instances do not share state

- **Given** two separate `TenantContext` instances A and B
- **When** `SetTenant(t)` is called on A
- **Then** B still reports `HasTenant == false`, because each instance owns its own `AsyncLocal` fields

#### Scenario: Guid.Empty is a settable tenant

- **Given** a fresh `TenantContext`
- **When** `SetTenant(Guid.Empty)` is called
- **Then** `HasTenant` returns true and `CurrentTenantGuid` returns `Guid.Empty` — the value is not treated as "unset"

### Requirement: Scoped tenant execution restores the previous tenant

The system SHALL, in every `WithTenant` / `WithTenantAsync` overload, capture the previous tenant
guid, name **and all-tenants flag**, set the requested tenant, **suspend any active all-tenants scope**,
run the delegate, and restore all three captured values in a `finally` block — restoring even when the
delegate throws.

#### Scenario: Nested scopes unwind to the outer tenant

- **Given** `SetTenant(outer)` has been called
- **When** `WithTenant(inner, null, () => { … })` completes
- **Then** during the delegate `CurrentTenantGuid` is `inner`, and after it returns `CurrentTenantGuid` is `outer` again

#### Scenario: A throwing delegate still restores

- **Given** `SetTenant(outer)` has been called
- **When** `WithTenantAsync(inner, null, () => throw new Exception())` is awaited and the exception propagates
- **Then** `CurrentTenantGuid` is `outer` and `CurrentTenantName` is the outer name

#### Scenario: Scope entered with no prior tenant

- **Given** a `TenantContext` with no tenant set
- **When** `WithTenant(t, "n", action)` returns
- **Then** `HasTenant` is false again, because the captured previous guid was null

#### Scenario: A nested tenant scope narrows reads inside an all-tenants scope

- **Given** code inside `WithAllTenants(...)` over a store holding one row per tenant
- **When** `WithTenant(t, null, () => store.Read())` runs
- **Then** only tenant `t`'s rows are returned — `WithTenant` clears `IsAllTenantsScope` for its duration, so `TenantFilter`'s `IsAllTenantsScope ? null : CurrentTenantGuid` resolves to `t`; the innermost explicit scope wins

#### Scenario: The per-tenant admin loop reads each tenant once

- **Given** `WithAllTenants(() => foreach (t in tenants) WithTenant(t, null, () => store.Read()))`
- **When** the loop runs over *n* tenants
- **Then** each iteration returns only that tenant's rows, and the all-tenants scope is restored between iterations so no iteration is left narrowed

#### Scenario: The suspended all-tenants scope is restored even when the delegate throws

- **Given** code inside `WithAllTenants(...)`
- **When** a nested `WithTenant` delegate throws and the exception propagates
- **Then** `IsAllTenantsScope` is true again, because the flag is restored in the same `finally` block as the tenant guid and name

#### Scenario: Reads and item writes agree on nested-scope precedence

- **Given** `WithAllTenants(() => WithTenant(t, ...))`
- **When** a row returned by a read inside that scope is then updated inside it
- **Then** the write is authorized — both paths resolve the innermost scope to `t`, where previously reads spanned all tenants while item writes narrowed to `t`

### Requirement: Explicit all-tenants (admin) scope

The system SHALL expose an `IsAllTenantsScope` flag and four `WithAllTenants` / `WithAllTenantsAsync`
overloads; `TenantContext` sets an `AsyncLocal<bool>` to true for the duration of the delegate and
restores the previous value in a `finally` block.

#### Scenario: Flag is true only inside the scope

- **Given** a `TenantContext` where `IsAllTenantsScope` is false
- **When** `WithAllTenants(() => { … })` runs
- **Then** `IsAllTenantsScope` is true inside the delegate and false again after it returns

#### Scenario: Nested all-tenants scopes restore the previous value, not false

- **Given** code already inside `WithAllTenants`
- **When** an inner `WithAllTenants` completes
- **Then** `IsAllTenantsScope` is still true, because the inner scope restored the captured `previous` value

#### Scenario: All-tenants scope is orthogonal to the tenant value

- **Given** `SetTenant(t)` has been called
- **When** `WithAllTenants(...)` is entered
- **Then** `HasTenant` remains true and `CurrentTenantGuid` remains `t`; only `IsAllTenantsScope` changes

#### Scenario: An all-tenants scope entered innermost still widens reads but not item writes

- **Given** an ambient tenant `t` — set via `SetTenant`, or by an enclosing `WithTenant` — and an inner `WithAllTenants(...)`
- **When** a read and an item-level write are performed inside that inner scope
- **Then** the read spans all tenants while the write is still refused for another tenant's row: `TenantFilter` tests `IsAllTenantsScope` first, `BelongsToCurrentTenant` tests `HasTenant` first. This asymmetry is the settled contract (TASK-127): an all-tenants scope over a tenant widens reads, never writes

### Requirement: Custom ITenantContext implementations fail closed for admin scope

The system SHALL default `ITenantContext.IsAllTenantsScope` to `false` and default every
`WithAllTenants` / `WithAllTenantsAsync` overload to invoking the delegate **without** establishing
any scope, so an implementation that does not override them never grants cross-tenant access.

#### Scenario: A hand-rolled context does not open admin scope

- **Given** a custom `ITenantContext` implementation that overrides nothing but the tenant members, with no tenant set
- **When** a `TenantIsolationMode.Strict` store read is performed inside `WithAllTenants(...)`
- **Then** `IsAllTenantsScope` is still false and the read throws `TenantScopeRequiredException`

### Requirement: Process-wide static tenant context for non-DI use

The system SHALL expose a `static class Tenant` holding one process-wide `TenantContext` in a
`private static readonly` field, surfaced as `Tenant.Current`, with `Set`, `Clear`, `Id`, `Name` and
`IsSet` shortcuts delegating to it.

#### Scenario: Static shortcuts delegate to the singleton

- **Given** nothing has set a tenant
- **When** `Tenant.Set(t, "Acme")` is called
- **Then** `Tenant.Id` returns `t`, `Tenant.Name` returns `"Acme"`, `Tenant.IsSet` is true, and `Tenant.Current.CurrentTenantGuid` returns `t`

#### Scenario: Wrappers silently fall back to the static singleton

- **Given** a `TenantStoreWrapper` constructed with `tenantContext: null`
- **When** it evaluates the tenant
- **Then** it uses `Models.Tenant.Current` — a different instance from any DI-scoped `ITenantContext` — with no warning or exception, so in a DI app the middleware's tenant is invisible to that wrapper and `Permissive` reads return every tenant's rows

### Requirement: Tenant isolation modes

The system SHALL define `TenantIsolationMode` with exactly two members — `Permissive = 0` (the
default in every wrapper constructor, extension and DI helper) and `Strict = 1` — and SHALL branch
on `_mode != TenantIsolationMode.Strict` / `_mode == TenantIsolationMode.Strict` at the guard sites.

#### Scenario: Default is Permissive

- **Given** `store.AsTenantAware()` called with no `mode` argument
- **When** the wrapper is constructed
- **Then** `_mode` is `TenantIsolationMode.Permissive`, so a no-tenant read returns all tenants' rows and a no-tenant create stamps `Guid.Empty`

#### Scenario: Strict is opt-in per wrapper

- **Given** `store.AsTenantAware(ctx, TenantIsolationMode.Strict)`
- **When** any read, count, filter-write or create runs with no tenant and no all-tenants scope
- **Then** the operation throws instead of operating across tenants

### Requirement: Tenant read predicate composition

The system SHALL compose the tenant predicate through `ModelByTenant<TModel>.Filter()`, which
returns `BaseFilter && (x => x.TenantGuid == tenant)` via
`ExpressionParameterReplacer.AndAlso` when `TenantGuid != null`, and returns `BaseFilter` unchanged
when `TenantGuid == null`, where `tenant` is `TenantGuid` read once when `Filter()` runs: reassigning
`TenantGuid` afterwards does not change a predicate already built.

#### Scenario: Caller filter is conjoined with the tenant predicate

- **Given** `new ModelByTenant<M>(t, x => x.Name == "a")`
- **When** `Filter()` is called
- **Then** the result is a single expression matching rows where `Name == "a"` AND `TenantGuid == t`

#### Scenario: Null tenant yields the caller's filter verbatim

- **Given** `new ModelByTenant<M>(null, x => x.Name == "a")`
- **When** `Filter()` is called
- **Then** the returned expression is `BaseFilter` with no tenant term, so the read spans every tenant

#### Scenario: Null tenant and null base filter yields null

- **Given** `new ModelByTenant<M>(null, null)`
- **When** `Filter()` is called
- **Then** it returns null, which downstream stores interpret as read-everything

#### Scenario: Guid.Empty is filtered on, not short-circuited

- **Given** `new ModelByTenant<M>(Guid.Empty, null)`
- **When** `Filter()` is called
- **Then** the result is `x => x.TenantGuid == Guid.Empty`, matching only rows whose tenant is the zero guid, and no exception is thrown

### Requirement: Reads and counts flow through a single overridable tenant seam

The system SHALL route every read and count in all four wrappers through
`protected virtual IFilter<T> TenantFilter(Expression<Func<T, bool>>? filter)`, which calls
`EnsureTenantForStrict()` and then constructs `ModelByTenant<T>(effectiveTenant, filter)`.

#### Scenario: Read by guid is tenant-scoped

- **Given** a wrapper with tenant `t` and an entity with guid `g` belonging to tenant `u`
- **When** `Read(g)` (or `ReadAsync(g)`) is called
- **Then** the composed filter is `Guid == g && TenantGuid == t`, so the inner store returns null

#### Scenario: Count is scoped identically to read

- **Given** a wrapper with tenant `t`
- **When** `Count(x => x.Active)` is called
- **Then** the inner store receives `Active && TenantGuid == t`

#### Scenario: Bulk read with paging keeps ordering and paging arguments

- **Given** `TenantBulkStoreWrapper` with tenant `t`
- **When** `Read(filter, orderBy, limit: 10, offset: 20)` is called
- **Then** the inner store receives the tenant-composed filter and the unchanged `orderBy`, `limit` and `offset`

#### Scenario: Overriding the seam changes every read path at once

- **Given** a subclass overriding `TenantFilter`
- **When** any of `Read`, `ReadOne`, `Count`, bulk `Read`, `Update(filter, …)` or `Delete(filter)` is called
- **Then** the override is what supplies the filter, because no path builds `ModelByTenant` itself

### Requirement: All-tenants scope widens reads even when a tenant is set

The system SHALL compute the effective read tenant as
`_tenantContext.IsAllTenantsScope ? (Guid?)null : _tenantContext.CurrentTenantGuid`, so an active
all-tenants scope suppresses the tenant predicate regardless of the ambient tenant value.

#### Scenario: Admin scope inside a tenant scope reads across tenants

- **Given** `SetTenant(t)` and code inside `WithAllTenants(...)`
- **When** `Read(x => x.Active)` is called
- **Then** the effective tenant is null and the inner store receives only `Active`, returning rows from every tenant

#### Scenario: Filter-based bulk writes do not widen with it

- **Given** a bulk wrapper, `SetTenant(t)`, inside `WithAllTenants(...)`
- **When** `Delete(x => x.Obsolete)` is called
- **Then** `TenantWriteFilter` throws `AmbiguousTenantWriteException` before anything is delegated, so no row in any tenant is deleted (see *Filtered writes in an all-tenants scope over a tenant are refused*)

#### Scenario: With no tenant set, filter-based bulk writes widen

- **Given** a bulk wrapper with no tenant set, inside `WithAllTenants(...)`
- **When** `Delete(x => x.Obsolete)` is called
- **Then** the inner store receives `x => x.Obsolete` with no tenant term, deleting matching rows in every tenant

### Requirement: Filtered writes in an all-tenants scope over a tenant are refused

The system SHALL route every bulk filtered write (`Update(filter, Action<T>)`, `Update(filter, PropertyUpdate<T>)`,
`Delete(filter)` and their async forms) through `TenantWriteFilter(operation, filter)`, which throws
`AmbiguousTenantWriteException` with that `Operation` (`"update"` or `"delete"`), `EntityType == typeof(T).Name` and
`AmbientTenantGuid == CurrentTenantGuid` when `IsAllTenantsScope && HasTenant`, and otherwise returns
`TenantFilter(filter)`.

#### Scenario: A filtered update or delete over an ambient tenant is refused and touches no row

- **Given** a bulk wrapper (Permissive or Strict) with tenant `t` inside `WithAllTenants(...)`, and rows in `t` and `u`
- **When** `Update(x => …, action)`, `Update(x => …, propertyUpdate)` or `Delete(x => …)` is called
- **Then** each throws `AmbiguousTenantWriteException` with the operation's name and `AmbientTenantGuid == t`, and the rows of both tenants are unchanged — it neither widens to every tenant nor narrows silently to `t`, which would let a `Count` and a `Delete` in one scope disagree

#### Scenario: Nesting WithTenant names the tenant a filtered write is for

- **Given** a bulk wrapper with ambient tenant `t`
- **When** `WithAllTenants(() => WithTenant(u, …, () => Delete(x => …)))` runs
- **Then** the inner `WithTenant` suspends the all-tenants scope, so the delete is scoped to `u` and is not refused

#### Scenario: The refusal reaches no TenantFilter override

- **Given** a subclass that overrides `TenantFilter`
- **When** a filtered write is refused in an all-tenants scope over a tenant
- **Then** no filter is built at all, and outside that state `TenantWriteFilter` returns `TenantFilter(filter)`, so the override applies to filtered writes as to reads

### Requirement: Strict mode refuses unscoped reads, counts and filter-writes

The system SHALL, in `EnsureTenantForStrict()`, throw `TenantScopeRequiredException` when
`_mode == Strict && !HasTenant && !IsAllTenantsScope`, with `Operation == "read"` and
`EntityType == typeof(T).Name`, and SHALL be a no-op otherwise.

#### Scenario: Strict read with no tenant throws

- **Given** a Strict wrapper over model `Invoice` with no tenant set and no all-tenants scope
- **When** `ReadAsync()` is called
- **Then** a `TenantScopeRequiredException` is thrown whose `Operation` is `"read"`, `EntityType` is `"Invoice"`, and message names Strict isolation and suggests `ITenantContext.WithAllTenants(...)`

#### Scenario: Filter-based bulk write reports operation "read"

- **Given** a Strict bulk wrapper with no tenant set
- **When** `Update(x => x.Active, propertyUpdate)` is called
- **Then** a `TenantScopeRequiredException` with `Operation == "read"` is thrown — the filter-write path shares the read seam and does not report its own operation name

#### Scenario: Permissive never throws from the seam

- **Given** a Permissive wrapper with no tenant set
- **When** `Count()` is called
- **Then** `EnsureTenantForStrict` does nothing and the inner store receives a null filter, counting every tenant's rows

#### Scenario: All-tenants scope satisfies Strict

- **Given** a Strict wrapper with no tenant set
- **When** `ReadAsync()` is called inside `WithAllTenantsAsync(...)`
- **Then** no exception is thrown and the read spans all tenants

### Requirement: Item-level write authorization

The system SHALL resolve the persisted row each item-level `Update` or `Delete` targets — via
`ReadStoredItems` / `ReadStoredItemsAsync`, which read by `Guid` **unscoped by tenant** — and SHALL
authorize the write with `EnsureWriteAuthorized`, throwing `TenantMismatchException` when it is
refused. When a row exists under the item's `Guid`, `BelongsToCurrentTenant` is applied to **that
stored row** and the caller-supplied `item.TenantGuid` is not consulted; when no row exists, it falls
back to `BelongsToCurrentTenant(item)` as a payload-consistency check. With a tenant set the check is
`subject.TenantGuid == CurrentTenantGuid`; with no tenant set it returns
`IsAllTenantsScope || _mode != TenantIsolationMode.Strict`.

#### Scenario: Cross-tenant update is refused

- **Given** a wrapper with tenant `t` and an item whose `TenantGuid` is `u`
- **When** `Update(item)` is called
- **Then** a `TenantMismatchException` is thrown with `Operation == "update"`, `ExpectedTenantGuid == t`, `ActualTenantGuid == u`, and message `"Cannot update item: it does not belong to the current tenant"`

#### Scenario: Cross-tenant delete is refused

- **Given** a wrapper with tenant `t` and an item whose `TenantGuid` is `u`
- **When** `DeleteAsync(item)` is awaited
- **Then** a `TenantMismatchException` with `Operation == "delete"` is thrown and no delete is delegated — the inner store receives only the read that resolves the targeted row

#### Scenario: Permissive with no tenant allows any item

- **Given** a Permissive wrapper with no tenant set
- **When** `Update(item)` is called for an item belonging to tenant `u`
- **Then** the write is delegated to the inner store — cross-tenant writes are permitted in this configuration

#### Scenario: Strict with no tenant refuses any item

- **Given** a Strict wrapper with no tenant set and no all-tenants scope
- **When** `Update(item)` is called
- **Then** `BelongsToCurrentTenant` returns false and a `TenantMismatchException` is thrown with `ExpectedTenantGuid == null`

#### Scenario: All-tenants scope allows any item even under Strict

- **Given** a Strict wrapper with no tenant set, inside `WithAllTenants(...)`
- **When** `Update(item)` is called for any tenant's item
- **Then** the write is delegated to the inner store

#### Scenario: All-tenants scope does not widen item writes when a tenant is set

- **Given** a wrapper with tenant `t`, inside `WithAllTenants(...)`, and an item whose `TenantGuid` is `u`
- **When** `Update(item)` is called
- **Then** `BelongsToCurrentTenant` still compares `u` against `t` and a `TenantMismatchException` is thrown — the `IsAllTenantsScope` branch is reachable only when no tenant is set, so item-level writes do not widen the way reads do, as the `TenantFilter` comment states (TASK-127)

#### Scenario: The guard reads the stored row, not the caller-supplied tenant

- **Given** a wrapper with tenant `t` and an item whose `Guid` identifies a row persisted under tenant `u`, with `item.TenantGuid` assigned `t` by the caller
- **When** `Update(item)` is called
- **Then** the wrapper reads the row back by `Guid`, applies `BelongsToCurrentTenant` to the persisted row, and throws `TenantMismatchException` with `ActualTenantGuid == u` — the row's real tenant, not the caller's claim; the write never reaches the inner store, which would otherwise key it on the primary field alone

#### Scenario: A payload tenant that disagrees with both the ambient tenant and the stored row is ignored

- **Given** a wrapper with tenant `t`, a row persisted under `t`, and `item.TenantGuid` assigned a third tenant `v` by the caller
- **When** `Update(item)` is called
- **Then** the write is authorized and delegated, because only the stored row's tenant is consulted — `item.TenantGuid` is not an input to the decision in either direction

#### Scenario: The stored-row read is deliberately not tenant-scoped

- **Given** a wrapper with tenant `t` resolving the row targeted by a write
- **When** `ReadStoredItems` issues the lookup
- **Then** it composes `ModelByGuid` alone with no tenant predicate, so another tenant's row is returned rather than filtered to null — a tenant-scoped read could not distinguish a foreign row from a missing one, and a missing row authorizes the write

#### Scenario: An update cannot re-home a row the caller owns

- **Given** a wrapper with tenant `t`, a row persisted under `t`, and `item.TenantGuid` assigned `u` by the caller
- **When** `Update(item)` is called
- **Then** `PreserveStoredTenant` restores `item.TenantGuid` and `item.TenantName` from the persisted row before delegation, so the row stays in `t` while the rest of the payload is applied

#### Scenario: Re-homing is permitted where cross-tenant writes are deliberate

- **Given** a wrapper with no tenant set, inside `WithAllTenants(...)` or not
- **When** `Update(item)` is called
- **Then** `PreserveStoredTenant` returns without touching the item, leaving the caller's per-item `TenantGuid` authoritative — matching `SetTenantGuidIfNeeded`'s behaviour on create in the same scopes

#### Scenario: An all-tenants scope over a tenant does not permit re-homing

- **Given** a wrapper with tenant `t` inside `WithAllTenants(...)`, a row persisted under `t`, and `item.TenantGuid` assigned `u` by the caller
- **When** `Update(item)` (or the async or bulk form) is called
- **Then** `PreserveStoredTenant` restores `t` and its name from the persisted row, as outside the scope: it returns early only when no tenant is set

#### Scenario: A write targeting no persisted row falls back to the payload check

- **Given** a wrapper with tenant `t` and an item whose `Guid` matches no persisted row
- **When** `Update(item)` is called with `item.TenantGuid` set to `u`
- **Then** a `TenantMismatchException` is thrown — there is no stored row to authorize against, and the payload check remains so an upserting inner store cannot be made to create a row homed in another tenant

#### Scenario: A batch is authorized in full before any item is stamped

- **Given** a bulk wrapper with tenant `t` and a batch whose first item is owned by `t` and whose second targets a row owned by `u`
- **When** `Update(items)` is called
- **Then** every item is passed through `EnsureWriteAuthorized` before `PreserveStoredTenant` runs on any of them, so the refusal leaves no earlier item re-stamped and nothing is delegated to the inner store

#### Scenario: The bulk wrappers resolve a batch in one read

- **Given** a bulk wrapper and a batch of `n` items carrying persisted Guids
- **When** `ReadStoredItems` / `ReadStoredItemsAsync` is called
- **Then** the bulk override issues a single `ModelsByGuid` read covering the batch rather than the base class's read per item, and the base per-item path is not used

### Requirement: Create stamps the ambient tenant onto the item

The system SHALL refuse a null single-item create with `ArgumentNullException`, as every store refuses it, and SHALL
call `SetTenantGuidIfNeeded(item)` before every create, which — when a tenant is
set, or when Permissive with no tenant — assigns `item.TenantGuid = CurrentTenantGuid ?? Guid.Empty`
and `item.TenantName = CurrentTenantName`, overwriting whatever the caller supplied.

#### Scenario: Ambient tenant overwrites a caller-supplied tenant

- **Given** a wrapper with tenant `t` and an item whose `TenantGuid` was pre-set to `u`
- **When** `Create(item)` is called
- **Then** `item.TenantGuid` is `t` and `item.TenantName` is the ambient tenant name before the inner store sees it

#### Scenario: Permissive with no tenant stamps Guid.Empty

- **Given** a Permissive wrapper with no tenant set
- **When** `CreateAsync(item)` is awaited
- **Then** `item.TenantGuid` is `Guid.Empty` and `item.TenantName` is null

#### Scenario: Strict with no tenant refuses to stamp

- **Given** a Strict wrapper over `Invoice` with no tenant set and no all-tenants scope
- **When** `Create(item)` is called
- **Then** a `TenantScopeRequiredException` is thrown with `Operation == "create"`, `EntityType == "Invoice"`, a message refusing to stamp `Guid.Empty`, and `item.TenantGuid` is left unmodified

#### Scenario: All-tenants scope leaves the caller's tenant untouched

- **Given** a wrapper with no tenant set, inside `WithAllTenants(...)`, and an item whose `TenantGuid` is `u`
- **When** `Create(item)` is called
- **Then** `SetTenantGuidIfNeeded` returns early, `item.TenantGuid` remains `u`, and `item.TenantName` is not overwritten

#### Scenario: A null create is refused

- **Given** a wrapper with tenant `t`
- **When** `Create(null)` / `CreateAsync(null)` is called
- **Then** `ArgumentNullException` is thrown before anything is stamped, as from an unwrapped store

#### Scenario: Bulk create stamps every item before the inner store sees the batch

- **Given** a bulk wrapper with tenant `t` and a sequence of three items
- **When** `Create(items)` is called
- **Then** the sequence is materialized once (`data as IReadOnlyCollection<T> ?? data.ToList()`), every item is stamped, and only then is the collection passed to the inner store, so a Strict no-tenant refusal is thrown before the inner store's create is called

### Requirement: Bulk collection writes are authorized all-or-nothing over a single materialization

The system SHALL, in bulk `Update(IEnumerable<T>)` and `Delete(IEnumerable<T>)`, materialize the
source once as `data as IReadOnlyCollection<T> ?? data.ToList()`, resolve the batch's persisted rows
in a single `ModelsByGuid` read, and pass every item through `EnsureWriteAuthorized` — throwing
`TenantMismatchException` carrying the refused row's tenant on the first failure, before any item is
stamped or written.

#### Scenario: One foreign item rejects the whole batch

- **Given** a bulk wrapper with tenant `t` and a list of five items, one of which targets a row persisted under tenant `u`
- **When** `Update(items)` is called
- **Then** a `TenantMismatchException` with `Operation == "update"` and `ActualTenantGuid == u` is thrown and none of the five is written

#### Scenario: The authorized set equals the persisted set for a lazy source

- **Given** a lazily-generated, non-deterministic `IEnumerable<T>` passed to `DeleteAsync(data)`
- **When** the authorization check passes
- **Then** the inner store is handed the already-materialized `items` collection, not the original lazy source, so the second enumeration cannot yield a different set

#### Scenario: An already-materialized collection is not copied

- **Given** a `List<T>` (an `IReadOnlyCollection<T>`) passed to bulk `Delete`
- **When** the wrapper materializes it
- **Then** the same instance is used — no defensive copy is taken

### Requirement: Filter-based bulk Update and Delete compose the tenant predicate

The system SHALL pass `TenantFilter(filter).Filter()!` to the inner store for
`Update(filter, Action<T>)`, `Update(filter, PropertyUpdate<T>)` and `Delete(filter)` in both the
sync and async bulk wrappers. Before the tenant predicate is added, the system SHALL check the
**caller's** filter in `RequireCallerFilter`: a null filter throws `ArgumentNullException`, and a
filter that reduces to every row is refused by `BoundedFilterGuard.Require` with
`WholeTableWriteException`, with the explicit `x => true` constant let through.

#### Scenario: Filter-based delete cannot reach another tenant's rows

- **Given** a bulk wrapper with tenant `t`
- **When** `Delete(x => x.Obsolete)` is called
- **Then** the inner store receives `x => x.Obsolete && x.TenantGuid == t`

#### Scenario: PropertyUpdate path is scoped identically to the Action path

- **Given** a bulk wrapper with tenant `t`
- **When** `UpdateAsync(x => x.Active, new PropertyUpdate<T>(…))` is awaited
- **Then** the inner store receives the tenant-composed filter and the unmodified `PropertyUpdate<T>`

#### Scenario: Permissive with no tenant affects every tenant

- **Given** a Permissive bulk wrapper with no tenant set
- **When** `Delete(x => x.Obsolete)` is called
- **Then** the inner store receives `x => x.Obsolete` alone and rows are deleted across every tenant

#### Scenario: A null filter is refused before the tenant term is added

- **Given** a bulk wrapper with tenant `t`
- **When** `Delete(null)` or `UpdateAsync(null, updates)` is called
- **Then** an `ArgumentNullException` naming `filter` is thrown and nothing reaches the inner store — the tenant-composed filter would otherwise be a bounded-looking "every row of tenant `t`" that the inner store's own guards accept

#### Scenario: A filter that reduces to every row is refused

- **Given** a bulk wrapper with tenant `t`
- **When** `Update(x => !empty.Contains(x.Name), action)` is called with an empty `empty`
- **Then** `BoundedFilterGuard` throws `WholeTableWriteException` for the caller's filter before `TenantFilter` runs, and the inner store is not called

#### Scenario: The explicit all-rows constant writes the whole tenant

- **Given** a bulk wrapper with tenant `t`
- **When** `Delete(x => true)` is called
- **Then** the guard lets it through and the inner store receives `x => true && x.TenantGuid == t`, deleting every row of tenant `t`

#### Scenario: The caller-filter check runs before the Strict seam

- **Given** a Strict bulk wrapper with no tenant set
- **When** `Delete(null)` is called
- **Then** `ArgumentNullException` is thrown rather than `TenantScopeRequiredException`, because `RequireCallerFilter` precedes `TenantFilter`

### Requirement: Async bulk wrapper aggregates within the tenant scope

The system SHALL implement `IAsyncAggregatableStore<T>` on `AsyncTenantBulkStoreWrapper`, running
`AggregateAsync(query)` as `StoreChain.AggregateThrough(_innerStore, query.WithFilter(TenantFilter(query.Filter).Filter()), ct)`,
so an aggregate is narrowed exactly as a read is. The sync bulk wrapper and the two non-bulk wrappers
SHALL NOT implement it.

#### Scenario: An aggregate counts only the current tenant's rows

- **Given** an `AsyncTenantBulkStoreWrapper` with tenant `t` over an aggregatable inner store holding rows of `t` and `u`
- **When** `AggregateAsync(query)` is awaited with a query filter `x => x.Active`
- **Then** the inner store receives a copy of the query whose filter is `Active && TenantGuid == t`

#### Scenario: Strict with no tenant refuses an aggregate

- **Given** a Strict async bulk wrapper with no tenant and no all-tenants scope
- **When** `AggregateAsync(query)` is awaited
- **Then** `TenantScopeRequiredException` with `Operation == "read"` is thrown, because the aggregate shares the read seam

#### Scenario: An inner store that cannot aggregate is reported

- **Given** an async bulk wrapper whose inner store does not implement `IAsyncAggregatableStore<T>`
- **When** `AggregateAsync(query)` is awaited
- **Then** `NotSupportedException` is thrown naming the inner store's type and the entity type

### Requirement: Save routes to create or update by the item's guid

The system SHALL, in `Save` / `SaveAsync`, return `Guid.Empty` for a null `data`, call
`Create`/`CreateAsync` and return its result when `data.Guid` is null or `Guid.Empty`, and otherwise
call `Update`/`UpdateAsync` and return `data.Guid`; when that update throws `EntityNotFoundException`
naming `data.Guid`, it SHALL call `Create`/`CreateAsync` with the same item and return its result. The
decision is delegated to the shared `StoreSave.Save` / `StoreSave.SaveAsync`, passed the wrapper's own
`Create` / `Update`, so the tenant guards and stamping run on whichever path is taken.

#### Scenario: New item is created and its allocated guid returned

- **Given** an item whose `Guid` is null
- **When** `SaveAsync(item)` is awaited
- **Then** `CreateAsync` runs (stamping the tenant) and the guid returned by the inner store's `CreateAsync` is returned — not read back off `data`

#### Scenario: Existing item is updated and authorized

- **Given** an item whose `Guid` is a non-empty guid and whose `TenantGuid` is `u`, with the wrapper's tenant being `t`
- **When** `Save(item)` is called
- **Then** the update path runs, `BelongsToCurrentTenant` fails, and `TenantMismatchException` is thrown

#### Scenario: An item with an unstored guid is created under that guid

- **Given** an item whose `Guid` is non-empty, no row is stored under it, its payload passes the tenant check, and the inner store's `Update` throws `EntityNotFoundException` naming that guid
- **When** `Save(item)` / `SaveAsync(item)` is called
- **Then** the exception is caught, the wrapper's `Create` path runs (stamping the tenant onto the item), the process delegate is applied at most once across both attempts, and the create result is returned
- **And** a `TenantMismatchException` from the update path's guard is not caught, so no create is attempted

#### Scenario: Null data is a silent no-op

- **Given** `data == null`
- **When** `Save(null)` is called
- **Then** `Guid.Empty` is returned, no tenant guard runs and the inner store is not touched

### Requirement: Wrapper passthrough and inner-store access

The system SHALL delegate `Init`/`InitAsync`, `Destroy`/`DestroyAsync` and `CreateInstance` straight
to the inner store with no tenant logic, expose the inner store via the explicit
`IStoreWrapper.GetInnerStore()` and via `GetInnerStoreAs<TInner>()` (an `as` cast), and SHALL throw
`ArgumentNullException` when constructed with a null inner store.

#### Scenario: Init is not tenant-guarded

- **Given** a Strict wrapper with no tenant set
- **When** `InitAsync()` is awaited
- **Then** the inner store's `InitAsync` runs and no tenant exception is thrown

#### Scenario: Unwrapping to an unrelated type yields null

- **Given** a wrapper over a `SqlStore<Invoice>`
- **When** `GetInnerStoreAs<IAsyncBulkStore<Invoice>>()` is called on a wrapper whose inner store does not implement it
- **Then** null is returned rather than an exception

#### Scenario: Null inner store is rejected at construction

- **Given** `new AsyncTenantStoreWrapper<IAsyncStore<M>, M>(null)`
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming `innerStore` is thrown

### Requirement: Bulk Read overload hides the single-result Read

The system SHALL declare the bulk `Read(filter, orderBy, limit, offset)` / `ReadAsync(...)` overloads
on `TenantBulkStoreWrapper` / `AsyncTenantBulkStoreWrapper` while the single-result
`Read(filter)` / `ReadAsync(filter)` remain declared on the base wrapper.

#### Scenario: A filter-only call on a bulk-typed reference returns a collection

- **Given** a variable typed `TenantBulkStoreWrapper<IBulkStore<M>, M>`
- **When** `Read(x => x.Active)` is written
- **Then** it binds to the derived bulk overload and returns `IEnumerable<M>`, because C# member lookup stops at the most-derived type declaring the name

#### Scenario: The no-argument bulk read is fully unscoped by delegation

- **Given** a bulk wrapper
- **When** `Read()` is called
- **Then** it delegates to `Read(null, null, null, null)`, so the tenant seam still runs and Strict still throws

### Requirement: AsTenantAware selects the bulk wrapper when the store is bulk

The system SHALL, in `TenantStoreExtensions.AsTenantAware`, test `store is IBulkStore<T>` /
`store is IAsyncBulkStore<T>` and return the bulk wrapper closed over the bulk interface, otherwise
the non-bulk wrapper, defaulting `tenantContext` to null and `mode` to `Permissive`.

#### Scenario: A bulk store gets bulk tenant scoping

- **Given** a store implementing `IAsyncBulkStore<M>` referenced as `IAsyncStore<M>`
- **When** `AsTenantAware()` is called
- **Then** an `AsyncTenantBulkStoreWrapper<IAsyncBulkStore<M>, M>` is returned, so filter-based writes are tenant-composed

#### Scenario: A non-bulk store gets the plain wrapper

- **Given** a store implementing only `IStore<M>`
- **When** `AsTenantAware(ctx, TenantIsolationMode.Strict)` is called
- **Then** a `TenantStoreWrapper<IStore<M>, M>` with `_mode == Strict` and the supplied context is returned

### Requirement: DI registration of tenant-aware repositories

The system SHALL, in `RepositoryServiceCollectionExtensions`, register the inner store and then a
repository factory that resolves `ITenantContext` via `sp.GetService<ITenantContext>() ?? Models.Tenant.Current`,
wraps the store with `innerStore.AsTenantAware(tenantContext, mode)` — so a bulk store gets the bulk
wrapper, as everywhere else — and constructs the repository via
`Activator.CreateInstance(typeof(TRepository), wrappedStore)`, throwing `InvalidOperationException`
when that yields null. The async registrations SHALL constrain `TRepository` to `IAsyncBaseRepository`
and the sync ones to `IBaseRepository`. Default lifetime is `Scoped`; default mode is `Permissive`.

#### Scenario: Repository receives a tenant-wrapped store

- **Given** `services.AddTenantAsyncRepositoryScoped<MyStore, MyRepository, MyModel>(TenantIsolationMode.Strict)`
- **When** `MyRepository` is resolved
- **Then** it is constructed with a tenant wrapper chosen by `AsTenantAware` — an `AsyncTenantStoreWrapper<IAsyncStore<MyModel>, MyModel>` for a non-bulk `MyStore` — built with mode `Strict` and the scoped `ITenantContext`

#### Scenario: A bulk inner store gets the bulk wrapper

- **Given** `TStore` implements `IAsyncBulkStore<TModel>`
- **When** `AddTenantAsyncRepository<TStore, TRepository, TModel>` or the store-factory overload builds the wrapper
- **Then** it is an `AsyncTenantBulkStoreWrapper<IAsyncBulkStore<TModel>, TModel>`, so a bulk repository can be constructed over it and its filtered writes are tenant-composed

#### Scenario: An async repository is registrable

- **Given** an async repository implementing `IAsyncBaseRepository` but not `IBaseRepository`
- **When** `AddTenantAsyncRepository`, `AddTenantAsyncRepositoryScoped` or the async store-factory overload is called with it
- **Then** the call compiles and registers it — the async overloads constrain `TRepository` to `IAsyncBaseRepository`

#### Scenario: Repository construction failure is reported

- **Given** a `TRepository` with no single-argument constructor accepting the wrapped store
- **When** the factory runs
- **Then** `Activator.CreateInstance` throws `MissingMethodException` and that exception propagates out of the factory — the `?? throw new InvalidOperationException` arm is never reached, because `CreateInstance` either throws or returns an instance of `typeof(TRepository)` that the `as TRepository` cast cannot turn into null

#### Scenario: No ITenantContext registered falls back to the static singleton

- **Given** a container with no `ITenantContext` registration
- **When** the repository factory runs
- **Then** `Models.Tenant.Current` is used, so any tenant an HTTP middleware set on a different instance is invisible

### Requirement: Tenant exception types are distinguishable but backward-compatible

The system SHALL derive `TenantMismatchException` from `UnauthorizedAccessException` and
`TenantScopeRequiredException` and `AmbiguousTenantWriteException` from `InvalidOperationException`, and SHALL carry
diagnostic detail in properties rather than in the message.

#### Scenario: Existing catch clauses keep working

- **Given** host code with `catch (UnauthorizedAccessException)` mapping to 403 and `catch (InvalidOperationException)` mapping to 500
- **When** a tenant mismatch and a missing-tenant refusal occur
- **Then** the mismatch is caught as `UnauthorizedAccessException` and the missing-tenant refusal as `InvalidOperationException`

#### Scenario: Tenant ids travel in properties, not the message

- **Given** a `TenantMismatchException("update", "Invoice", t, u)`
- **When** `Message` is read
- **Then** it is exactly `"Cannot update item: it does not belong to the current tenant"` with no guids in it, while `ExpectedTenantGuid`, `ActualTenantGuid`, `Operation` and `EntityType` expose the detail

#### Scenario: Scope-required exception exposes the refused operation

- **Given** a `TenantScopeRequiredException`
- **When** its properties are read
- **Then** `Operation` is `"read"` or `"create"` and `EntityType` is the entity type name or null

#### Scenario: The ambiguous-write exception keeps the tenant id out of its message

- **Given** an `AmbiguousTenantWriteException("delete", "Invoice", t)`
- **When** its properties and `Message` are read
- **Then** `Operation`, `EntityType` and `AmbientTenantGuid == t` carry the detail, and the message names nesting `WithTenant` without containing `t`

### Requirement: Birko.Data.Tenant HTTP tenant resolution order

The system SHALL, in `Birko.Data.Tenant.Middleware.TenantMiddleware.ResolveTenantGuid`, try in order:
the configured header (default `X-Tenant-Id`), the configured query-string key, the configured route
key, then `CustomTenantResolver` — returning the first value that `Guid.TryParse` accepts **paired
with a description of the source that produced it**, and null when nothing resolves. Each source is
skipped when its configured key is null or empty. Configured key names are stripped of quotes,
backslashes and control characters in the description, because it reaches a hand-written JSON body.

#### Scenario: Header wins over query string

- **Given** `TenantQueryStringKey = "tenant"`, a request with header `X-Tenant-Id: {a}` and query `?tenant={b}`
- **When** the middleware runs
- **Then** tenant `a` is set

#### Scenario: An unparseable header falls through to later sources

- **Given** header `X-Tenant-Id: not-a-guid` and `TenantQueryStringKey = "tenant"` with `?tenant={b}`
- **When** the middleware runs
- **Then** tenant `b` is set, because the header branch only returns on a successful `Guid.TryParse`

#### Scenario: Route value must be a string

- **Given** `TenantRouteKey = "tenantId"` whose route value is a `Guid` object rather than a string
- **When** the middleware runs
- **Then** the `is string routeValue` pattern fails and resolution continues to `CustomTenantResolver`

#### Scenario: Query-string and route sources are opt-in

- **Given** default options (`TenantQueryStringKey` and `TenantRouteKey` are null)
- **When** a request arrives with `?TenantId=…`
- **Then** neither source is consulted and only the header and custom resolver can produce a tenant

### Requirement: Birko.Data.Tenant middleware sets HttpContext.Items and can require a tenant

The system SHALL, when a tenant resolves, call `SetTenant(guid, ResolveTenantName(...))`, store
the guid in `context.Items[options.TenantContextKey]` (default key `"TenantId"`) and additionally
publish it via `ResolvedTenant.Publish(context, guid, source)` under the fixed key; when no tenant
resolves and `RequireTenant` is true, SHALL short-circuit with HTTP `400`, content type
`application/json`, and a serialized `{ error = "Tenant Required", message = … }` body; and when
`RequireTenant` is false SHALL continue the pipeline with no tenant.

#### Scenario: Missing tenant with RequireTenant returns 400

- **Given** `RequireTenant = true` and a request with no tenant source
- **When** the middleware runs
- **Then** the response status is `400`, the content type is `application/json`, the body is the serialized error object using the injected `ISerializer` (defaulting to `SystemJsonSerializer`), and `_next` is never invoked

#### Scenario: Custom required-message is used verbatim

- **Given** `RequireTenant = true` and `TenantRequiredMessage = "Send X-Tenant-Id"`
- **When** the 400 is written
- **Then** the `message` field is `"Send X-Tenant-Id"`; with the option null it is `"A valid tenant identifier is required"`

#### Scenario: Tenant name resolution order

- **Given** `TenantNameHeaderName = "X-Tenant-Name"` present on the request and a `CustomTenantNameResolver` also configured
- **When** the name is resolved
- **Then** a non-empty header value is returned and the custom resolver is not called; with the header absent or empty the custom resolver is called with the context and resolved guid; with neither, the name is null

#### Scenario: Missing tenant without RequireTenant proceeds unscoped

- **Given** default options (`RequireTenant = false`) and a request with no tenant source
- **When** the middleware runs
- **Then** `SetTenant` is never called, `HttpContext.Items` is untouched, and the pipeline continues — a Permissive store downstream then reads across all tenants

### Requirement: Birko.Data.Tenant middleware clears the tenant it set, in a finally

The system SHALL, when this middleware set a tenant, run the rest of the pipeline in a `try` and call
`ClearTenant()` in the `finally`; when it set none, it SHALL continue the pipeline and clear nothing
(TASK-708). `TenantContext`'s `AsyncLocal` state is undone when the async call returns either way; the
rule matters for an `ITenantContext` that keeps its state otherwise, which the interface allows.

#### Scenario: A downstream exception does not leave the tenant set

- **Given** a request that resolves tenant `t` and a downstream middleware that throws (synchronously or as a faulted task)
- **When** the exception propagates out of `InvokeAsync`
- **Then** `ClearTenant()` has run: the catching caller and a later flow see `HasTenant == false`, on a field-backed context as on `TenantContext`

#### Scenario: A request with no tenant keeps an outer tenant

- **Given** `RequireTenant = false`, a request with no tenant source, and an outer flow that had already set tenant `t` on the same context instance
- **When** the middleware completes
- **Then** `ClearTenant()` is not called and the context still reports `t`

### Requirement: UseTenantMiddleware takes ITenantContext per request, not from the root provider

The system SHALL, in `TenantMiddlewareExtensions.UseTenantMiddleware`, build the options, verify that
`ITenantContext` is registered **without instantiating it** (via `IServiceProviderIsService`), throw
`InvalidOperationException` naming `AddTenantContext()` when it is not, and pass a **null** context plus
the options as constructor arguments to `UseMiddleware<TenantMiddleware>`.
`TenantMiddleware.InvokeAsync` SHALL accept `ITenantContext` as a second parameter, which ASP.NET Core
injects from the **request** scope, and SHALL use a constructor-supplied context in preference to it when
one was given.

Resolving the context at wiring time is what SH-H049 removed: `builder.ApplicationServices` is the root
provider, so under the documented `AddTenantContextScoped()` the middleware set the tenant on an instance
no request-scoped store ever read. Because `TenantContext` keeps its state in **instance** `AsyncLocal`
fields, those stores saw `HasTenant == false`, and the tenant wrappers deliberately fail open there — so
they operated across every tenant. The presence check is deliberately made through
`IServiceProviderIsService` rather than a resolve, because resolving a scoped service from the root
provider is the thing being removed and throws under `ValidateScopes`.

#### Scenario: Unregistered context fails at startup

- **Given** an app that never called `AddTenantContext`
- **When** `UseTenantMiddleware()` runs
- **Then** an `InvalidOperationException` is thrown whose message names `ITenantContext` and instructs the caller to call `services.AddTenantContext()`

#### Scenario: A scoped registration is observed by the request's own stores

- **Given** `AddTenantContextScoped()` and `UseTenantMiddleware()`
- **When** a request carrying a tenant identifier is served
- **Then** the middleware sets the tenant on the `ITenantContext` resolved from **that request's** scope, so a store resolving `ITenantContext` from the same scope observes it — and the root-provider instance is never touched

#### Scenario: A hand-supplied context still wins

- **Given** `new TenantMiddleware(next, pinnedContext, options)` — a non-DI or test pipeline
- **When** `InvokeAsync(context, injectedContext)` runs
- **Then** the tenant is set on `pinnedContext` and `injectedContext` is left untouched, so a pipeline that deliberately pins one instance is unaffected

### Requirement: Tenant context DI lifetimes

The system SHALL register `ITenantContext` → `TenantContext` through `services.Add` with the
requested `ServiceLifetime` (default `Scoped`) in `AddTenantContext`, and offer
`AddTenantContext<T>` for a custom implementation plus `AddTenantContextSingleton`,
`AddTenantContextScoped` and `AddTenantContextTransient` shortcuts.

#### Scenario: Default lifetime is scoped

- **Given** `services.AddTenantContext()`
- **When** the descriptor is inspected
- **Then** its `ServiceType` is `ITenantContext`, `ImplementationType` is `TenantContext` and `Lifetime` is `Scoped`

#### Scenario: Registration is additive, not idempotent

- **Given** `AddTenantContextSingleton()` followed by `AddTenantContextScoped()`
- **When** `ITenantContext` is resolved
- **Then** two descriptors exist (plain `Add`, not `TryAdd`), and the last registration wins for a single resolution

### Requirement: Birko.Security.AspNetCore tenant resolver abstraction

The system SHALL define `ITenantResolver.ResolveAsync(HttpContext, CancellationToken)` returning
`Task<TenantInfo?>`, where `TenantInfo` is a sealed record of `Guid TenantGuid`,
`string? TenantName = null` and `Dictionary<string, string>? Metadata = null`.

#### Scenario: A resolver reports "no tenant" as null

- **Given** any `ITenantResolver`
- **When** the request carries no usable tenant signal
- **Then** the resolver returns null rather than a `TenantInfo` with a zero guid

### Requirement: Header-based tenant resolution

The system SHALL, in `HeaderTenantResolver`, read the first value of `X-Tenant-Id`, return null when
it is absent or fails `Guid.TryParse`, and otherwise return a `TenantInfo` with that guid and the
first value of `X-Tenant-Name` as the name.

#### Scenario: Valid header resolves

- **Given** headers `X-Tenant-Id: {t}` and `X-Tenant-Name: Acme`
- **When** `ResolveAsync` is awaited
- **Then** `TenantInfo(t, "Acme")` is returned

#### Scenario: Malformed header resolves to nothing

- **Given** header `X-Tenant-Id: 12345`
- **When** `ResolveAsync` is awaited
- **Then** null is returned and no exception is thrown

#### Scenario: A zero guid header is accepted as a tenant

- **Given** header `X-Tenant-Id: 00000000-0000-0000-0000-000000000000`
- **When** `ResolveAsync` is awaited
- **Then** `TenantInfo(Guid.Empty, …)` is returned — parsing succeeds and no zero-check is applied

#### Scenario: Name header without id resolves to nothing

- **Given** only `X-Tenant-Name: Acme`
- **When** `ResolveAsync` is awaited
- **Then** null is returned, because the id gate is evaluated first

### Requirement: Subdomain-based tenant resolution

The system SHALL, in `SubdomainTenantResolver`, extract a subdomain from `Request.Host.Host` and
delegate to the caller-supplied `lookupAsync(subdomain, ct)`, returning null without calling the
lookup when the host is empty, when a configured `baseDomain` is not an `OrdinalIgnoreCase` suffix of
the form `"." + baseDomain`, when no dot precedes position 1 in base-domain-less mode, or when the
extracted subdomain is empty. A null `lookupAsync` SHALL be refused at construction with `ArgumentNullException`.

#### Scenario: Base-domain mode strips the suffix

- **Given** `baseDomain = "example.com"` and host `tenant1.example.com`
- **When** `ResolveAsync` is awaited
- **Then** `lookupAsync("tenant1", ct)` is called and its result returned

#### Scenario: Base domain is normalized by trimming leading dots

- **Given** the resolver constructed with `baseDomain = ".example.com"`
- **When** host `tenant1.example.com` is resolved
- **Then** the suffix test uses `".example.com"` once, so the subdomain is `"tenant1"`

#### Scenario: Apex domain resolves to nothing

- **Given** `baseDomain = "example.com"` and host `example.com`
- **When** `ResolveAsync` is awaited
- **Then** the `EndsWith(".example.com")` test fails and null is returned

#### Scenario: A foreign host is rejected

- **Given** `baseDomain = "example.com"` and host `tenant1.evil.com`
- **When** `ResolveAsync` is awaited
- **Then** null is returned and the lookup is never called

#### Scenario: Multi-level subdomain is passed through whole

- **Given** `baseDomain = "example.com"` and host `a.b.example.com`
- **When** `ResolveAsync` is awaited
- **Then** `lookupAsync("a.b", ct)` is called

#### Scenario: Base-domain-less mode takes the first label

- **Given** no `baseDomain` and host `tenant1.example.com`
- **When** `ResolveAsync` is awaited
- **Then** `lookupAsync("tenant1", ct)` is called; with host `localhost` (no dot) or a host starting with `.`, null is returned

### Requirement: Birko.Security.AspNetCore tenant middleware always clears in a finally

The system SHALL, in `Birko.Security.AspNetCore.TenantMiddleware`, receive `ITenantResolver` and
`ITenantContext` as `InvokeAsync` parameters (resolved per request), set the tenant when the resolver
returns non-null and publish it via `ResolvedTenant.Publish` naming the resolver's type, invoke the
rest of the pipeline in a `try`, and call `ClearTenant()` in the `finally`.

#### Scenario: The tenant is cleared even when the pipeline throws

- **Given** a request that resolves tenant `t` and a downstream throw
- **When** the exception propagates
- **Then** `ClearTenant()` has run, as in `Birko.Data.Tenant.Middleware.TenantMiddleware` (TASK-708)

#### Scenario: Per-request injection sees the scoped context

- **Given** `ITenantContext` registered scoped
- **When** `InvokeAsync` runs
- **Then** the container supplies the request-scoped instance as a method parameter, so downstream request-scoped consumers observe the tenant it sets

#### Scenario: There is no require-tenant option

- **Given** a request whose resolver returns null
- **When** the middleware runs
- **Then** the pipeline continues with no tenant and no `401` — this middleware has no `RequireTenant` equivalent

#### Scenario: Resolution honours request abortion

- **Given** a client that disconnects
- **When** `ResolveAsync(context, context.RequestAborted)` is awaited
- **Then** the resolver receives the request's cancellation token

### Requirement: The ASP.NET tenant-context adapter narrows the Birko contract

The system SHALL define a separate `Birko.Security.AspNetCore.ITenantContext` exposing only
`CurrentTenantGuid`, `CurrentTenantName`, `HasTenant`, `SetTenant` and `ClearTenant`, and SHALL
implement it in `TenantContextAdapter` by delegating each member to a wrapped
`Birko.Data.Tenant.Models.ITenantContext`, refusing a null one at construction with `ArgumentNullException`.

#### Scenario: Delegation is one-to-one

- **Given** a `TenantContextAdapter` over a `TenantContext`
- **When** `SetTenant(t, "Acme")` is called on the adapter
- **Then** the underlying Birko context reports `CurrentTenantGuid == t`, and the adapter's getters read straight through

#### Scenario: Admin scope is not expressible through the adapter

- **Given** code holding only a `Birko.Security.AspNetCore.ITenantContext`
- **When** it looks for a cross-tenant scope
- **Then** no `IsAllTenantsScope`, `WithAllTenants` or `WithTenant` member exists on that interface, so the deliberate-cross-tenant path is unreachable without reaching for the Birko interface

### Requirement: Every tenant a request addresses must agree with the caller's tenant claim

The system SHALL, in `TenantHeaderClaimGuardMiddleware`, collect every tenant the request addresses —
the `ResolvedTenant` published on `HttpContext.Items`, the ambient `ITenantContext` tenant, and a
parseable literal `X-Tenant-Id` header — de-duplicate them by guid, compare each to
`currentUser.TenantGuid ?? Guid.Empty` and, on the first disagreement, short-circuit with HTTP `403`,
content type `application/json` and a body naming the source that was used together with
`"Code":"Tenant.HeaderClaimMismatch"`.

#### Scenario: A tenant resolved from any source is refused

- **Given** an authenticated non-wildcard caller whose claim tenant is `t`, and a request resolving to `{u}` through a query-string key, a route value, a renamed tenant header, a `CustomTenantResolver`, a `SubdomainTenantResolver` or any custom `ITenantResolver`
- **When** the middleware runs
- **Then** the response is `403` with code `Tenant.HeaderClaimMismatch` and `_next` is never invoked

#### Scenario: Header naming another tenant is refused

- **Given** an authenticated non-wildcard caller whose claim tenant is `t` and header `X-Tenant-Id: {u}`
- **When** the middleware runs
- **Then** the response is `403` with code `Tenant.HeaderClaimMismatch` and `_next` is never invoked — checked from the literal header even when no tenant middleware ran, so an app that never wired resolution is still guarded

#### Scenario: A system-scope token cannot name a real tenant

- **Given** an authenticated non-wildcard caller with no `tenant_id` claim (so the claim resolves to `Guid.Empty`) addressing `{u}` through any source
- **When** the middleware runs
- **Then** the request is refused with `403`

#### Scenario: Matching tenant passes

- **Given** claim tenant `t` and a request addressing `{t}`
- **When** the middleware runs
- **Then** the pipeline continues unchanged

#### Scenario: A guard that cannot see the resolution does not degrade to a pass-through

- **Given** an `ITenantContext` that never observed the resolution (the root-provider binding of SH-H049 under a scoped registration) and a published `ResolvedTenant` of `{u}`
- **When** the middleware runs
- **Then** the request is still refused, because the published resolution is per-request and independent of any container lifetime

#### Scenario: A configured key name cannot break out of the response body

- **Given** a `TenantQueryStringKey` containing a double quote, and a mismatching tenant
- **When** the 403 body is written
- **Then** quotes, backslashes and control characters are stripped from the source description, leaving the JSON well-formed

### Requirement: The resolved tenant is published per-request under a fixed key

The system SHALL, in `ResolvedTenant`, expose the constant key `"Birko.Tenant.Resolved"`, a
`Publish(HttpContext, Guid, string)` that stores a `ResolvedTenant(TenantGuid, Source)` on
`HttpContext.Items`, and a `From(HttpContext)` returning it or null; and both
`Birko.Data.Tenant.Middleware.TenantMiddleware` and `Birko.Security.AspNetCore.TenantMiddleware` SHALL
call `Publish` whenever they resolve a tenant.

#### Scenario: Each source names itself

- **Given** a tenant resolved from a query-string key, a route value, a header, a custom delegate or an `ITenantResolver`
- **When** the resolution is published
- **Then** the `Source` describes that specific door, so the refusal body can name it

#### Scenario: Nothing is published when nothing resolved

- **Given** a request no source resolves a tenant from
- **When** `From` is called downstream
- **Then** null is returned and the guard treats the request as addressing no tenant

#### Scenario: The key is not the configurable context key

- **Given** a consumer that changed `TenantMiddlewareOptions.TenantContextKey`
- **When** the guard reads the resolution
- **Then** it still finds it, because `HttpContextItemKey` is a fixed constant — a guard keyed on a configurable name would be defeated by the same class of configuration change as the hard-coded `X-Tenant-Id` constant it replaced

### Requirement: Deliberate pass-throughs of the tenant/claim guard

The system SHALL invoke `_next` without comparison when
`BirkoSecurityOptions.RequireTenantHeaderMatchesClaim` is false, when the request addresses no tenant
at all, when `currentUser.IsAuthenticated` is false, or when wildcard permissions are enabled and
the caller's permissions contain `"*"`. A source whose value fails `Guid.TryParse` resolves to no
tenant and therefore lands in the addresses-no-tenant case rather than being a separate check.

#### Scenario: No tenant addressed means the claim is the only source

- **Given** an authenticated caller whose request resolves no tenant and sends no `X-Tenant-Id`
- **When** the middleware runs
- **Then** the request proceeds — required so header-less transports such as server-sent events keep working

#### Scenario: Anonymous endpoints are not gated

- **Given** an unauthenticated request carrying `X-Tenant-Id: {u}`
- **When** the middleware runs
- **Then** the request proceeds, since there is no claim to compare against

#### Scenario: Wildcard holders may address any tenant

- **Given** `WildcardPermissionEnabled` and a caller whose permissions contain `"*"`, with header `X-Tenant-Id: {u}` and claim tenant `t`
- **When** the middleware runs
- **Then** the request proceeds

#### Scenario: An unparseable source is treated as absent

- **Given** an authenticated caller with claim tenant `t` and a header, query-string or route value that fails `Guid.TryParse`
- **When** the middleware runs
- **Then** the request proceeds without a 403, on the grounds that no resolver produces a tenant from it, so it cannot scope anything

#### Scenario: Opting out makes the middleware a pass-through

- **Given** `RequireTenantHeaderMatchesClaim = false`
- **When** any request arrives, matching or not
- **Then** `_next` is invoked immediately and no source is read

### Requirement: Header-guard wiring

The system SHALL expose `UseBirkoTenantHeaderGuard(this IApplicationBuilder)`, which sets
`app.Properties["Birko.Security.TenantHeaderGuard"]` (`TenantHeaderGuardStartupCheck.Marker`) to true
and then calls `app.UseMiddleware<TenantHeaderClaimGuardMiddleware>()`, safe to call unconditionally.
`AddBirkoSecurity` registers a `TenantHeaderGuardStartupCheck` startup filter that, after the app's
pipeline is built, throws `InvalidOperationException` when `RequireTenantHeaderMatchesClaim` is true
and the marker is absent.

#### Scenario: Registration is a single call

- **Given** an app builder
- **When** `UseBirkoTenantHeaderGuard()` is called
- **Then** `TenantHeaderClaimGuardMiddleware` is added to the pipeline at that position, and with the option disabled it behaves as a pass-through rather than needing conditional registration

#### Scenario: A pipeline without the guard refuses to start

- **Given** `AddBirkoSecurity` with the default `RequireTenantHeaderMatchesClaim = true` and an app that never calls `UseBirkoTenantHeaderGuard()`
- **When** the host builds its pipeline
- **Then** an `InvalidOperationException` is thrown telling the caller to call `app.UseBirkoTenantHeaderGuard()` after `UseAuthentication()` or to set `RequireTenantHeaderMatchesClaim = false`

#### Scenario: Opting out starts without the guard

- **Given** `RequireTenantHeaderMatchesClaim = false` and no `UseBirkoTenantHeaderGuard()` call
- **When** the host builds its pipeline
- **Then** it starts as before

### Requirement: Published events capture the ambient tenant

The system SHALL, in `TenantEventEnricher.EnrichAsync` (whose context parameter is declared `EventContext?`), assign
`context.TenantGuid = _tenantContext.CurrentTenantGuid` when `context is not null` and
`_tenantContext.HasTenant`, and otherwise leave `context.TenantGuid` untouched. The constructor
SHALL throw `ArgumentNullException` for a null tenant context.

#### Scenario: The publishing tenant is stamped

- **Given** ambient tenant `t` and an `EventContext` with a null `TenantGuid`
- **When** `EnrichAsync(@event, context)` is awaited
- **Then** `context.TenantGuid` is `t`

#### Scenario: No ambient tenant leaves the context null

- **Given** no tenant in scope
- **When** `EnrichAsync` is awaited on a context whose `TenantGuid` is null
- **Then** it stays null — a genuine system / cross-tenant event

#### Scenario: An existing value is overwritten by the ambient tenant

- **Given** a context whose `TenantGuid` was already `u`, and ambient tenant `t`
- **When** `EnrichAsync` is awaited
- **Then** `context.TenantGuid` becomes `t`; the guard only prevents overwriting with null, not overwriting a different tenant

#### Scenario: A null context is tolerated

- **Given** `context == null`
- **When** `EnrichAsync(@event, null)` is awaited
- **Then** it completes without throwing

### Requirement: Background event dispatch restores the publishing tenant

The system SHALL, in `TenantEventScopeAccessor.RunWithScopeAsync`, throw `ArgumentNullException` for
a null `body`, run the body inside `WithTenantAsync(tenant, null, body)` when
`context?.TenantGuid is Guid tenant`, and inside `WithAllTenantsAsync(body)` when the context is null
or its `TenantGuid` is null. Every all-tenants dispatch SHALL be recorded, before the body runs, on
`AllTenantsDispatches` — current state keyed by `EventContext.Source` (`"(unknown)"` when null or
empty) as an `AllTenantsDispatch(Source, Count, LastDispatchedAt)` — and announced through
`OnAllTenantsDispatch`, whose throwing subscribers are counted in `SubscriberFailures` and never
propagated.

#### Scenario: A tenant-attributed event dispatches inside that tenant

- **Given** an `EventContext` with `TenantGuid == t`
- **When** `RunWithScopeAsync(context, handler)` is awaited
- **Then** the handler runs with `CurrentTenantGuid == t`, so a Strict tenant-scoped repository inside it works

#### Scenario: Guid.Empty scopes rather than widens

- **Given** an `EventContext` with `TenantGuid == Guid.Empty`
- **When** the body is dispatched
- **Then** it runs inside `WithTenantAsync(Guid.Empty, …)` — scoped to the zero tenant, not across all tenants

#### Scenario: A tenant-less event dispatches cross-tenant

- **Given** an `EventContext` with a null `TenantGuid`
- **When** the body is dispatched
- **Then** it runs inside `WithAllTenantsAsync`, so `IsAllTenantsScope` is true and Strict operations are permitted across tenants

#### Scenario: A null event context is treated as tenant-less

- **Given** `context == null`
- **When** `RunWithScopeAsync(null, body)` is awaited
- **Then** the `?.` short-circuits and the body runs inside `WithAllTenantsAsync`

#### Scenario: All-tenants dispatches are counted per source

- **Given** two dispatches of events with `Source == "billing"` and a null `TenantGuid`
- **When** `AllTenantsDispatches` is read
- **Then** it holds one entry for `"billing"` with `Count == 2` and the UTC time of the last dispatch; a tenant-attributed dispatch adds nothing

#### Scenario: A throwing diagnostic subscriber does not fail the dispatch

- **Given** an `OnAllTenantsDispatch` subscriber that throws
- **When** a tenant-less event is dispatched
- **Then** the handler still runs inside `WithAllTenantsAsync`, the exception is swallowed, and `SubscriberFailures` is incremented

### Requirement: Event/tenant bridge registration registers both halves as singletons

The system SHALL, in `AddEventTenantScope`, throw `ArgumentNullException` for a null service
collection or a null tenant context, and register `IEventScopeAccessor` → `TenantEventScopeAccessor`
and `IEventEnricher` → `TenantEventEnricher` as singleton **factories** returning one pre-built
instance each over that `ITenantContext`, both running one shared `TenantContextWiringCheck` before
they return; the parameterless overload SHALL use `Birko.Data.Tenant.Models.Tenant.Current`.

#### Scenario: Both sides share one context instance

- **Given** `services.AddEventTenantScope(myContext)`
- **When** both halves are resolved
- **Then** both are instances constructed over `myContext`, so what the enricher captures is what the accessor restores

#### Scenario: The default overload binds the static singleton

- **Given** `services.AddEventTenantScope()`
- **When** the bridge is used
- **Then** it observes `Tenant.Current`, and the wiring check refuses it unless the app's `ITenantContext` registration is that same instance or absent

#### Scenario: A mismatched registration is refused when the bridge is first built

- **Given** `services.AddEventTenantScope()` and `AddTenantContext*` — which registers `typeof(TenantContext)`, a **different** instance, whose `AsyncLocal` state is per-instance
- **When** the container first resolves `IEventScopeAccessor` or `IEventEnricher` (with the outbox hosted, at host start)
- **Then** an `InvalidOperationException` is thrown explaining that every tenant event would be stamped as a system event and dispatched across all tenants, instead of the bridge silently widening tenant-scoped events
- **And** `AddBirkoSecurity` is accepted, because it registers `_ => Tenant.Current` — the same instance the bridge holds

### Requirement: The event/tenant bridge checks the application's context by identity

The system SHALL, in `TenantContextWiringCheck.Verify`, once per bridge registration (double-checked
under a lock), resolve `ITenantContext` from a throwaway scope it disposes, and throw
`InvalidOperationException` when a context is registered and is not `ReferenceEquals` to the context
the bridge reads. No registered context SHALL pass. A passing check SHALL not run again; a failing one
runs again on the next resolve.

#### Scenario: Identity, not lifetime, decides

- **Given** an `ITenantContext` registered scoped as `_ => Tenant.Current`, and the bridge over `Tenant.Current`
- **When** the check runs
- **Then** it passes, although the registration is scoped

#### Scenario: A separate singleton is refused

- **Given** `AddTenantContextSingleton()` and `AddEventTenantScope()`
- **When** either half is first resolved
- **Then** the check throws, because the singleton `TenantContext` is not `Tenant.Current`

#### Scenario: No registered context passes

- **Given** a container with no `ITenantContext` registration
- **When** either half is first resolved
- **Then** the check passes, since the application can only be using the context it gave the bridge

#### Scenario: The check registers late enough to see the app's registration

- **Given** `AddEventTenantScope()` called before `AddBirkoSecurity()`
- **When** the container is built and the bridge resolved
- **Then** the check sees the later `ITenantContext` registration, because it runs in the factories rather than in `AddEventTenantScope`

### Requirement: Tenant-scoped sync resolves exactly one tenant per run

The system SHALL, in `TenantSyncProvider.ResolveTenantScope`, resolve the run's tenant **once** per
`PreviewAsync`/`SyncAsync` call as `TenantSyncOptions.TenantGuid` when set and otherwise the ambient
`CurrentTenantGuid` when `HasTenant` is true, and SHALL supply that one value to the fetch predicates,
the save predicates, the knowledge scope and the result alike. The system SHALL
throw `TenantMismatchException` when an explicit option tenant and an ambient tenant are both present
and differ, and SHALL throw `TenantScopeRequiredException` when neither source supplies a tenant and
the entity type declares a `TenantGuid` property; both refusals SHALL be suppressed while
`ITenantContext.IsAllTenantsScope` is active. The system SHALL NOT mutate the caller's `SyncOptions`
instance or promote a plain `SyncOptions` into a `TenantSyncOptions`.

#### Scenario: An explicit tenant with no ambient tenant scopes the whole run

- **Given** `TenantSyncOptions { TenantGuid = u }`, no ambient tenant, and remote items belonging to `u` and to `t`
- **When** `SyncAsync(options)` runs
- **Then** the knowledge store is queried with `u` **and** only `u`'s items are written — the writes are scoped to the same tenant the knowledge is keyed to

#### Scenario: The ambient tenant is used when the options name none

- **Given** a `TenantSyncOptions` with a null `TenantGuid` and ambient tenant `t`
- **When** `SyncAsync(options)` runs
- **Then** the run resolves to `t`, and the caller's options instance is returned unmodified — its `TenantGuid` is still null after the call

#### Scenario: An explicit tenant agreeing with the ambient one is allowed

- **Given** `TenantSyncOptions { TenantGuid = t }` and ambient tenant `t`
- **When** `SyncAsync(options)` runs
- **Then** the run proceeds scoped to `t`

#### Scenario: An explicit tenant contradicting the ambient one is refused

- **Given** `TenantSyncOptions { TenantGuid = u }` and ambient tenant `t`, with no all-tenants scope
- **When** `SyncAsync(options)` or `PreviewAsync(options)` runs
- **Then** `TenantMismatchException` is thrown before any store is read — the contradiction is not resolved by precedence

#### Scenario: No tenant from either source is refused, not widened

- **Given** a tenant-scoped entity type, no ambient tenant and no `TenantGuid` on the options
- **When** `SyncAsync(options)` runs
- **Then** `TenantScopeRequiredException` is thrown and nothing is written, rather than every tenant being synced

#### Scenario: A non-tenant entity type needs no tenant

- **Given** an entity type with no `TenantGuid` property and no tenant in scope
- **When** `SyncAsync(options)` runs
- **Then** the run proceeds unscoped — there is no tenant to scope it by

#### Scenario: An explicit all-tenants scope is the sanctioned cross-tenant run

- **Given** a tenant-scoped entity type, no tenant in scope, inside `WithAllTenantsAsync`
- **When** `SyncAsync(options)` runs
- **Then** no exception is thrown and every tenant's items are synced

#### Scenario: An all-tenants scope with an explicit tenant still narrows

- **Given** `WithAllTenantsAsync` around `SyncAsync(new TenantSyncOptions { TenantGuid = u })`
- **When** the run executes
- **Then** only `u`'s items are synced — the per-tenant admin loop scopes each iteration

#### Scenario: Knowledge is keyed by scope and tenant

- **Given** effective tenant `t` and scope `"invoices"`
- **When** the provider loads knowledge and last-sync time
- **Then** the engine runs on a clone of the options whose `Scope` is `TenantScope("invoices", t)` = `"invoices@tenant:{t:N}"`, so knowledge reads, `GetLastSyncTimeAsync` and `SetLastSyncTimeAsync` all use that tenant-qualified scope

#### Scenario: The result reports the caller's scope and the resolved tenant

- **Given** effective tenant `t`, scope `"invoices"`, and ambient tenant `t` named `"Acme"`
- **When** `SyncAsync(options)` returns
- **Then** it is a `TenantSyncResult` with `Scope == "invoices"`, `TenantGuid == t` and `TenantName` taken from `TenantSyncOptions.TenantName`, else `"Acme"` because the resolved tenant equals the ambient one; `PreviewAsync` likewise sets `preview.Scope` back to `"invoices"`

### Requirement: Tenant sync scopes the fetch predicates, not only the save predicates

The system SHALL, in `ApplyTenantFiltering`, conjoin a `TenantGuid`-equality predicate onto both
`LocalFetchPredicate` and `RemoteFetchPredicate` (via `ExpressionParameterReplacer.AndAlso`) and wrap
`CanSaveToLocal` and `CanSaveToRemote` with a reflection-based `BelongsToTenant` check, whenever the
run resolved a tenant and the entity type declares a `TenantGuid` property. `BuildTenantPredicate`
SHALL emit an unlifted equality for a `Guid` or `Guid?` property and return null for any other
property type, in which case `ApplyTenantFiltering` SHALL refuse the scoped run with `NotSupportedException`
naming the type; an explicit all-tenants run is unaffected (TASK-650: with no predicate, a run scoped to one
tenant fetched, compared and recorded every tenant's rows, only its writes being blocked). The shared engine SHALL additionally enforce the fetch predicate in process on the
materialized rows, so the tenant guarantee does not depend on the backend honouring the predicate.
`ApplyTenantFiltering` SHALL return a new `SyncFilterOptions<T>` and never write to the caller's
instance.

#### Scenario: Another tenant's rows never enter the comparison

- **Given** resolved tenant `t` and remote items belonging to `t` and to `u`
- **When** `PreviewAsync` runs
- **Then** only `t`'s entities appear in `preview.Items` — `u`'s rows are neither enumerated, version-hashed nor counted as ToCreate/ToUpdate/ToDelete

#### Scenario: A non-nullable TenantGuid is scoped like a nullable one

- **Given** a canonical `ITenant` entity whose `TenantGuid` is a non-nullable `Guid`
- **When** the fetch predicate is built and applied
- **Then** only the resolved tenant's rows are fetched

#### Scenario: A backend that ignores the predicate is still scoped

- **Given** a store whose filter translation discards the predicate it is handed
- **When** the engine materializes the rows
- **Then** rows failing the tenant fetch predicate are dropped in-process, so no foreign row reaches the compare or delete paths

#### Scenario: A reused filter instance scopes each run independently

- **Given** one `SyncFilterOptions<T>` reused across `foreach (t) SyncAsync(new TenantSyncOptions { TenantGuid = t }, filterOptions)`
- **When** the loop runs
- **Then** each run's tenant term is composed onto a copy, so the caller's predicates are unchanged after each call and no run is conjoined with an earlier tenant

#### Scenario: Cross-tenant items are not saved

- **Given** resolved tenant `t` and an item whose `TenantGuid` is `u` reaching the create branch in the Download direction
- **When** the create branch consults `CanSaveToLocal`
- **Then** it returns false and `progress.SkippedItems` is incremented instead of the item being written locally

#### Scenario: A caller's predicate is preserved as a conjunction

- **Given** a caller-supplied `CanSaveToRemote` and resolved tenant `t`
- **When** the wrapped predicate runs
- **Then** the item must both belong to `t` and satisfy the caller's predicate

#### Scenario: A caller's fetch predicate is preserved as a conjunction

- **Given** a caller-supplied `RemoteFetchPredicate` and resolved tenant `t`
- **When** the fetch runs
- **Then** rows must satisfy both terms — the tenant term is composed with the caller's predicate, not substituted for it

#### Scenario: An entity type with no TenantGuid property is never filtered

- **Given** a model without a `TenantGuid` property
- **When** `ApplyTenantFiltering` runs
- **Then** the fetch and save predicates are left as supplied, and `BelongsToTenant` (if reached) returns true

#### Scenario: A scoped run over a TenantGuid that is not a Guid is refused

- **Given** a model whose `TenantGuid` is a `string`, and resolved tenant `t`
- **When** `PreviewAsync` or `SyncAsync` runs
- **Then** `NotSupportedException` is thrown before anything is fetched; inside `WithAllTenantsAsync` the same run
  previews every row as before

#### Scenario: A TenantGuid that is not a Guid excludes the item

- **Given** a model declaring `TenantGuid` whose value on an instance is null or not a `Guid`
- **When** `BelongsToTenant(item, t)` runs
- **Then** it returns false, excluding the item — the allow-all path is reserved for types with no such property at all

#### Scenario: Deletes consult the save predicate

- **Given** resolved tenant `t` and an item resolved to `SyncAction.Delete`
- **When** the delete branch runs
- **Then** `CanSaveToLocal`/`CanSaveToRemote` is consulted first, exactly as the create and update branches do, and a blocked delete increments `progress.SkippedItems` instead of removing the row

#### Scenario: No resolved tenant leaves filtering off

- **Given** a run that resolved no tenant (an explicit all-tenants scope, or a non-tenant entity type)
- **When** `ApplyTenantFiltering` runs
- **Then** no wrapping happens and every item on both sides is eligible, regardless of its `TenantGuid`

### Requirement: Sync knowledge is kept apart by a tenant-qualified scope

The system SHALL keep each tenant's sync knowledge apart by running the engine under
`TenantScope(scope, tenantGuid)`, which returns `"{scope}@tenant:{tenantGuid:N}"` for a resolved
tenant and the caller's `scope` unchanged otherwise, so any `IAsyncSyncKnowledgeItemStore<TKnowledge>`
can be used and no knowledge item carries a tenant of its own.

#### Scenario: Knowledge is keyed to the tenant the writes were scoped to

- **Given** a run resolved to tenant `u` over stores holding items of `u` and `t`
- **When** the knowledge updates are written
- **Then** every knowledge item is written under the scope `"{scope}@tenant:{u:N}"`, and no foreign entity's guid appears among them

#### Scenario: Two tenants' knowledge for one scope does not collide

- **Given** runs for tenants `t` and `u` with the same `Scope` against one knowledge store
- **When** each loads its knowledge and last-sync time
- **Then** each reads only the rows of its own tenant-qualified scope, so one tenant's sync cannot mark another's items as already synced or deleted

#### Scenario: No tenant anywhere uses the caller's scope

- **Given** a run that resolved no tenant (a non-tenant entity type, or an all-tenants scope)
- **When** knowledge is read and written
- **Then** the caller's `Scope` is used as given, so that knowledge is separate from every tenant's

### Requirement: Tenant sync runs the shared engine

The system SHALL implement `TenantSyncProvider<TStore, T, TKnowledge>` (where `TStore : IAsyncBulkStore<T>`,
`T : AbstractModel`, `TKnowledge : AbstractModel, ISyncKnowledgeItem`) over one
`AsyncSyncProvider<TStore, T, TKnowledge>` built from the local store, remote store and knowledge
store, and SHALL contribute only the resolved tenant, the tenant-qualified scope and the tenant
filter options; the batch loop, action decision, conflict resolution, version hashing, preview and
error collection SHALL be the engine's. The engine SHALL be handed `options.Clone()` with only its
`Scope` replaced, so the caller's `SyncOptions` is never written to. The non-generic
`ISyncProvider` entry points SHALL accept a null filter or a `SyncFilterOptions<T>` and throw
`ArgumentException` for filter options of any other type.

#### Scenario: The caller's options are not mutated

- **Given** a `TenantSyncOptions` with `Scope == "invoices"` and `Direction == Upload`
- **When** `SyncAsync(options)` runs as an initial sync
- **Then** `options.Scope` is still `"invoices"`, `options.Direction` is still `Upload` and `options.TenantGuid` is unchanged — only the engine's clone carries the qualified scope

#### Scenario: A filter of another entity type is refused

- **Given** a provider over `Invoice`
- **When** `((ISyncProvider)provider).SyncAsync(options, new SyncFilterOptions<Customer>())` is awaited
- **Then** an `ArgumentException` naming `filterOptions` is thrown rather than the run proceeding unfiltered

#### Scenario: Engine failures surface as the engine reports them

- **Given** a local store whose `ReadAsync` throws
- **When** `PreviewAsync` and `SyncAsync` are awaited
- **Then** the outcome is the shared engine's — the provider adds no catch of its own, and `SyncAsync` copies the engine's `Success`, counts, `Errors`, timing, `Direction` and `IsInitialSync` into the `TenantSyncResult`

### Requirement: Tenant-scoped sync queue keys

The system SHALL, in `TenantSyncQueue`, default its context to `Tenant.Current`, override
`GetQueueKey(string scope)` to return `"{scope}_{CurrentTenantGuid}"` when a tenant is in scope and
the base key otherwise, and expose an explicit-tenant `EnqueueAsync(scope, tenantGuid, op, ct)` and
`GetQueueLength(scope, tenantGuid)` that resolve `tenantGuid ?? (HasTenantContext ? CurrentTenantGuid : null)`
and key via the base two-argument `GetQueueKey`. `CurrentTenantGuid` SHALL be null when no tenant is in scope, never
`Guid.Empty`.

#### Scenario: Two tenants queue independently for the same scope

- **Given** tenant `t` and tenant `u` both enqueuing scope `"invoices"`
- **When** the keys are computed
- **Then** they are `"invoices_{t}"` and `"invoices_{u}"`, so each tenant's pending operations are queued and counted under its own key — but execution still serializes across tenants, because `EnqueueWithKeyAsync` awaits the one inherited `SemaphoreSlim` sized by `maxConcurrentSyncs` (default 1) that every key shares

#### Scenario: No tenant falls back to the bare scope key

- **Given** no tenant in scope
- **When** `GetQueueKey("invoices")` runs
- **Then** it returns `"invoices"` (the base implementation)

#### Scenario: An explicit tenant overrides the ambient one

- **Given** ambient tenant `t`
- **When** `EnqueueAsync("invoices", u, op)` is awaited
- **Then** the key is `"invoices_{u}"`

#### Scenario: A null explicit tenant with no ambient tenant yields the bare scope

- **Given** no tenant in scope
- **When** `GetQueueLength("invoices", null)` is called
- **Then** `GetEffectiveTenantGuid` returns null, the base `GetQueueKey(scope, null)` returns `"invoices"`, and the length of that queue is reported (0 when absent)

### Requirement: Tenant-aware sync setup helpers

The system SHALL expose `TenantSyncProviderExtensions.CreateTenantSync` and `WithTenantSync` to build
a `TenantSyncProvider<TStore, T, TKnowledge>` over a local store, a remote store, an
`IAsyncSyncKnowledgeItemStore<TKnowledge>` and an optional `ITenantContext`; `CreateTenantSync`
returns a `TenantSyncSetup<TStore, T, TKnowledge>` carrying the provider and the knowledge store. The
entity's `Guid` identity SHALL come from the `T : AbstractModel` constraint rather than a runtime check.

#### Scenario: A model without a Guid identity cannot be closed over

- **Given** a model type that does not derive from `AbstractModel`
- **When** `TenantSyncProvider<TStore, T, TKnowledge>` is closed over it
- **Then** it does not compile — there is no runtime `Guid`-property check

#### Scenario: Null stores are rejected

- **Given** a null local store, remote store or knowledge store
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming that parameter is thrown by the shared engine's constructor

#### Scenario: Omitted context defaults to the static singleton

- **Given** `CreateTenantSync(knowledgeStore)` with no `tenantContext`
- **When** the provider resolves the tenant
- **Then** it reads `Data.Tenant.Models.Tenant.Current`
