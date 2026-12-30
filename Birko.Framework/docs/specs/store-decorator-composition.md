---
area: store-decorator-composition
generated-at: d663da783a645b0f29e2cfa3dfb9bb9f4dc13b82
generated-on: 2026-12-29
sources:
  - ../Birko.CQRS.EventSourcing/CommandCauseBehavior.cs
  - ../Birko.CQRS.EventSourcing/CommandCauseServiceCollectionExtensions.cs
  - ../Birko.CQRS.EventSourcing/RecordInCauseAttribute.cs
  - ../Birko.Data.Composition/StoreWrapperBuilder.cs
  - ../Birko.Data.EventSourcing/Diffs/CauseUndoPlanner.cs
  - ../Birko.Data.EventSourcing/Diffs/EntityDiff.cs
  - ../Birko.Data.EventSourcing/Diffs/EntityDiffer.cs
  - ../Birko.Data.EventSourcing/Diffs/EntityRebuilder.cs
  - ../Birko.Data.EventSourcing/Diffs/EventFieldPolicy.cs
  - ../Birko.Data.EventSourcing/Events/DomainEvent.cs
  - ../Birko.Data.EventSourcing/Events/EventCauseReader.cs
  - ../Birko.Data.EventSourcing/Events/EventCauseScope.cs
  - ../Birko.Data.EventSourcing/Events/EventMetadata.cs
  - ../Birko.Data.EventSourcing/Events/EventStoreConcurrencyException.cs
  - ../Birko.Data.EventSourcing/Events/IEvent.cs
  - ../Birko.Data.EventSourcing/Events/IEventStore.cs
  - ../Birko.Data.EventSourcing/Models/EventRecord.cs
  - ../Birko.Data.EventSourcing/Models/IEventSourced.cs
  - ../Birko.Data.EventSourcing/Stores/AbstractAsyncEventStore.cs
  - ../Birko.Data.EventSourcing/Stores/AsyncEventSourcingBulkStoreWrapper.cs
  - ../Birko.Data.EventSourcing/Stores/AsyncEventSourcingStoreWrapper.cs
  - ../Birko.Data.EventSourcing/Stores/AsyncStoreEventStore.cs
  - ../Birko.Data.EventSourcing/Stores/EventSourcingBulkStoreWrapper.cs
  - ../Birko.Data.EventSourcing/Stores/EventSourcingOptions.cs
  - ../Birko.Data.EventSourcing/Stores/EventSourcingStoreExtensions.cs
  - ../Birko.Data.EventSourcing/Stores/EventSourcingStoreWrapper.cs
  - ../Birko.Data.EventSourcing/Stores/EventStoreFactoryExtensions.cs
  - ../Birko.Data.EventSourcing/Stores/RestoreResult.cs
  - ../Birko.Data.EventSourcing/Stores/UndoResult.cs
  - ../Birko.Data.Patterns/Concurrency/AsyncVersionedStoreWrapper.cs
  - ../Birko.Data.Patterns/Concurrency/ConcurrentUpdateException.cs
  - ../Birko.Data.Patterns/Concurrency/IVersioned.cs
  - ../Birko.Data.Patterns/Concurrency/VersionedStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncAuditBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncAuditStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncDefaultStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncSluggableBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncSluggableStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncSoftDeleteBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncSoftDeleteStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncTimestampBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AsyncTimestampStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AuditBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/AuditStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/DefaultStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/EntitySoftDeletedException.cs
  - ../Birko.Data.Patterns/Decorators/SlugGenerator.cs
  - ../Birko.Data.Patterns/Decorators/SluggableBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/SluggableStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/SoftDeleteBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/SoftDeleteFilter.cs
  - ../Birko.Data.Patterns/Decorators/SoftDeleteStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/TimestampBulkStoreWrapper.cs
  - ../Birko.Data.Patterns/Decorators/TimestampStamp.cs
  - ../Birko.Data.Patterns/Decorators/TimestampStoreWrapper.cs
  - ../Birko.Data.Patterns/Models/IAuditContext.cs
  - ../Birko.Data.Patterns/Models/IAuditable.cs
  - ../Birko.Data.Patterns/Models/IDefaultMarker.cs
  - ../Birko.Data.Patterns/Models/ISluggable.cs
  - ../Birko.Data.Patterns/Models/ISoftDeletable.cs
  - ../Birko.Data.Stores/AuditSuppression.cs
  - ../Birko.Data.Stores/ISoftDeleteStoreWrapper.cs
  - ../Birko.Data.Stores/StampingScopes.cs
  - ../Birko.Telemetry/AsyncInstrumentedBulkStoreWrapper.cs
  - ../Birko.Telemetry/AsyncInstrumentedStoreWrapper.cs
  - ../Birko.Telemetry/InstrumentedBulkStoreWrapper.cs
  - ../Birko.Telemetry/InstrumentedStoreWrapper.cs
  - ../Birko.Telemetry/StoreInstrumentation.cs
  - ../Birko.Telemetry/StoreInstrumentationExtensions.cs
  - ../Birko.Telemetry/StoreTypeNames.cs
  - ../Birko.Time.Abstractions/Core/IDateTimeProvider.cs
  - ../Birko.Time.Abstractions/Providers/SystemDateTimeProvider.cs
  - ../Birko.Time.Abstractions/Providers/TestDateTimeProvider.cs
# source-commits: omitted — every source is inside this repo, so `generated-at` covers them (regen step 5c).
shaped-by: [FEATURE-014, FEATURE-026, FEATURE-028]
# Evidence pass 2026-12-23 over 706 feature-linked tasks: 565 resolved, 141 did not (no reachable commit whose subject
# leads with the id, the state gate, or a collided id: TASK-554, 597 and 812 each named two tasks). A consumer's own id ("Symbio TASK-819") is not evidence. Earlier entries kept append-only.
shaped-by-derived: true
shaped-by-unresolved: 141
---
# Store decorator wrappers and runtime composition

## Purpose

Cross-cutting persistence concerns — timestamping, who-changed-what auditing, soft deletion, URL slug
generation, single-default enforcement, and optimistic concurrency — are implemented once as *decorators*
that wrap any store rather than being re-implemented per storage backend. Each decorator implements the
same store interface it wraps (`IStore<T>` / `IAsyncStore<T>` / `IBulkStore<T>` / `IAsyncBulkStore<T>`),
delegates to an inner store, and adds its own behaviour before or after delegating. `StoreWrapperBuilder`
assembles a chain of these decorators at runtime by probing which marker interfaces the entity type
implements, because the marker checks cannot be expressed as C# generic constraints. Anything that
persists a Birko entity — repositories, services, tenant-scoped stores — sits on top of whatever chain
the builder produced, so the decorators' ordering and their sync/async differences are directly visible
in what gets written to storage. Two further decorators share the same shape: the event-sourcing wrappers
(`Birko.Data.EventSourcing`), which the builder places innermost, and the telemetry wrappers
(`Birko.Telemetry`), which record metrics and traces around every operation and are composed by hand.

## Requirements

### Requirement: Interface-probed chain assembly

The system SHALL, in `StoreWrapperBuilder.Build<T>`, wrap a raw `IAsyncBulkStore<T>` with one decorator per
marker interface that `typeof(T)` implements, applying them innermost-to-outermost in the fixed order
EventSourcing, Timestamp, Audit, Tenant, SoftDelete, Sluggable, Default — so the resulting chain reads
outermost-to-innermost as Default, Sluggable, SoftDelete, Tenant, Audit, Timestamp, EventSourcing, raw store.

#### Scenario: Entity implementing no marker interface

- **Given** an entity type `T : AbstractModel, new()` that implements none of `IEventSourced`, `ITimestamped`, `IAuditable`, `ITenant`, `ISoftDeletable`, `ISluggable`, `IDefault`
- **When** `StoreWrapperBuilder.Build(rawStore)` is called
- **Then** the raw store instance itself is returned, with no decorator applied

#### Scenario: Entity implementing every marker interface with every context supplied

- **Given** `T` implements `IEventSourced`, `ITimestamped`, `IAuditable`, `ITenant`, `ISoftDeletable`, `ISluggable` and `IDefault`, and a clock, `IAuditContext`, `ITenantContext` and `IAsyncEventStore` are all passed
- **When** `Build` is called
- **Then** the returned store is an `AsyncDefaultStoreWrapper<IAsyncBulkStore<T>, T>` whose inner store is an `AsyncSluggableBulkStoreWrapper`, then `AsyncSoftDeleteBulkStoreWrapper`, then `AsyncTenantBulkStoreWrapper`, then `AsyncAuditBulkStoreWrapper`, then `AsyncTimestampBulkStoreWrapper`, then `AsyncEventSourcingBulkStoreWrapper`, then the raw store

#### Scenario: Timestamp applied without any explicit context

- **Given** `T` implements only `ITimestamped` and `Build` is called with no `clock`, no `auditContext`, no `tenantContext` and no `eventStore`
- **When** `Build` returns
- **Then** exactly one decorator — `AsyncTimestampBulkStoreWrapper<IAsyncBulkStore<T>, T>` — wraps the raw store

### Requirement: Context-gated decorators

The system SHALL apply the Audit, Tenant and EventSourcing decorators only when BOTH the marker interface is
implemented AND the corresponding context argument (`auditContext`, `tenantContext`, `eventStore`) is
non-null, and SHALL apply the Timestamp, SoftDelete, Sluggable and Default decorators on the marker interface
alone with no context precondition.

#### Scenario: Auditable entity with no audit context

- **Given** `T` implements `IAuditable` but `auditContext` is left null
- **When** `Build` is called
- **Then** no `AsyncAuditBulkStoreWrapper` is present in the chain and `CreatedBy`/`UpdatedBy` are never stamped

#### Scenario: Tenant entity with no tenant context

- **Given** `T` implements `ITenant` but `tenantContext` is null
- **When** `Build` is called
- **Then** no tenant decorator is applied and writes are not tenant-scoped, regardless of the `tenantMode` argument

#### Scenario: Event-sourced entity with no event store

- **Given** `T` implements `IEventSourced` but `eventStore` is null
- **When** `Build` is called
- **Then** no `AsyncEventSourcingBulkStoreWrapper` is applied and no events are recorded

### Requirement: Ordering consequences of the assembled chain

The system SHALL place the uniqueness-enforcing decorators (Default, Sluggable) and SoftDelete OUTSIDE the
Tenant decorator, and the Tenant decorator OUTSIDE the enriching decorators (Audit, Timestamp,
EventSourcing) — so that the probe and corrective queries the outer decorators issue against their own
inner store pass through the tenant filter and the soft-delete filter, while a tenant guard rejection
occurs before any event is recorded. The one exception is the slug probe, which asks beneath the SoftDelete
decorator directly inside it, though still through Tenant, because a soft-deleted row keeps its slug (TASK-638).

#### Scenario: Single-default uniqueness is scoped per tenant

- **Given** a chain built for a `T` implementing `IDefault` and `ITenant` with a tenant context in scope, and rows with `IsDefault = true` existing in two different tenants
- **When** an entity with `IsDefault = true` is created
- **Then** `AsyncDefaultStoreWrapper.UnsetOtherDefaultsAsync` reads `e => e.IsDefault` through the inner tenant decorator, so only the current tenant's other defaults are cleared and the sibling tenant's default row is left untouched

#### Scenario: A soft-deleted row keeps its slug

- **Given** a chain built for a `T` implementing `ISluggable` and `ISoftDeletable`, and an existing row with `Slug = "widget"` whose `DeletedAt` is non-null
- **When** a new entity resolving to base slug `widget` is created
- **Then** the Sluggable wrapper's probe (`SlugProbe`) asks the store beneath the `ISoftDeleteStoreWrapper` directly inside it, so the deleted row is seen and the new entity gets `widget-2`; the wrapper's own reads still pass through SoftDelete and hide the deleted row (TASK-638: through SoftDelete the probe said "free" for a slug the unique index still held, and the store refused the create)

#### Scenario: Corrective default-clearing writes pass through the inner enrichers

- **Given** a chain of Default → Sluggable → SoftDelete → Timestamp → raw, and two existing rows with `IsDefault = true`
- **When** a third entity with `IsDefault = true` is created
- **Then** `UnsetOtherDefaultsAsync` calls `_innerStore.UpdateAsync(toUpdate, storeDelegate: null, ct)` on the Sluggable wrapper, so the two demoted sibling rows additionally have their slugs re-resolved by the Sluggable wrapper and their `UpdatedAt`/`PrevUpdatedAt` re-stamped by the Timestamp wrapper

### Requirement: Clock defaulting in the builder

The system SHALL, when `StoreWrapperBuilder.Build` is called with a null `clock`, substitute a newly
constructed `SystemDateTimeProvider` and pass that same instance to every clock-consuming decorator in the
chain.

#### Scenario: Null clock supplied

- **Given** `T` implements `ITimestamped` and `ISoftDeletable` and `clock` is null
- **When** `Build` is called
- **Then** both the Timestamp and SoftDelete decorators receive the same `SystemDateTimeProvider` instance, whose `UtcNow` returns `DateTime.UtcNow`

#### Scenario: Test clock supplied

- **Given** a `TestDateTimeProvider` constructed with no argument (so `UtcNow` is `2026-01-01T12:00:00Z`) is passed as `clock`
- **When** an entity is created through the chain
- **Then** `CreatedAt` and `UpdatedAt` are `2026-01-01T12:00:00Z`, and after `Advance(TimeSpan.FromHours(1))` a subsequent update stamps `UpdatedAt` as `2026-01-01T13:00:00Z`

### Requirement: Tenant wrapper substitution

The system SHALL use a caller-supplied `tenantWrapperFactory` in place of the built-in tenant decorator when
that delegate is non-null, and otherwise construct `AsyncTenantBulkStoreWrapper<,>` with the supplied
`tenantMode`, defaulting `tenantMode` to `TenantIsolationMode.Permissive`.

#### Scenario: Custom fail-closed tenant wrapper injected

- **Given** `T` implements `ITenant`, a non-null `tenantContext`, and a `tenantWrapperFactory` returning a custom wrapper
- **When** `Build` is called
- **Then** the factory is invoked with the current inner store and the tenant context, its return value is used as the tenant link in the chain, and `tenantMode` is ignored

#### Scenario: Default isolation mode

- **Given** `T` implements `ITenant`, a non-null `tenantContext`, and no `tenantMode` argument
- **When** `Build` is called
- **Then** `AsyncTenantBulkStoreWrapper` is constructed with `TenantIsolationMode.Permissive`

### Requirement: Reflection-based decorator construction

The system SHALL construct each decorator by closing its open generic type over `(IAsyncBulkStore<T>,
typeof(T))` and invoking `Activator.CreateInstance` with the current inner store as the first constructor
argument followed by the decorator's context arguments, casting the result back to `IAsyncBulkStore<T>`.

#### Scenario: Decorator closed over the interface, not the concrete store type

- **Given** a raw store whose concrete type is `AsyncInMemoryStore<T>`
- **When** `Build` wraps it with the Timestamp decorator
- **Then** the constructed type is `AsyncTimestampBulkStoreWrapper<IAsyncBulkStore<T>, T>` — the `TStore` type argument is the interface, not `AsyncInMemoryStore<T>`, so the decorator can only reach interface members of the inner store

#### Scenario: Event sourcing decorator receives a null positional argument

- **Given** `T` implements `IEventSourced` and an `eventStore` is supplied
- **When** the EventSourcing decorator is constructed
- **Then** `Activator.CreateInstance` is called with the argument list `(store, eventStore, null, effectiveClock)` — the third argument is passed as a literal null

### Requirement: Builder scope limits

The system SHALL expose composition through `StoreWrapperBuilder` only for async bulk stores
(`IAsyncBulkStore<T>` in, `IAsyncBulkStore<T>` out) with `T` constrained to `AbstractModel, new()`, and
SHALL NOT include the optimistic-concurrency decorators in any generated chain — refusing an `IVersioned` `T`
with `NotSupportedException` before any decorator is constructed, rather than returning a chain that never
checks or increments `Version`.

#### Scenario: No synchronous composition entry point

- **Given** a consumer holding an `IBulkStore<T>` and wanting the sync `TimestampBulkStoreWrapper`, `AuditBulkStoreWrapper`, `SoftDeleteBulkStoreWrapper`, `SluggableBulkStoreWrapper` and `DefaultStoreWrapper` chain
- **When** they look for a builder overload accepting `IBulkStore<T>`
- **Then** none exists — the sync decorators must be composed by hand, in whatever order the consumer chooses

#### Scenario: Versioned entity is refused

- **Given** `T` implements `IVersioned` (with or without any other marker interface)
- **When** `StoreWrapperBuilder.Build` is called
- **Then** a `NotSupportedException` is thrown directly (not wrapped in a `TargetInvocationException`) whose message names `T`, states that the builder has no optimistic-concurrency link, and tells the caller to wrap the store in `AsyncVersionedStoreWrapper` themselves; no chain is returned

### Requirement: Inner-store exposure

The system SHALL let callers reach the immediately wrapped store — and only that one level — via
`IStoreWrapper.GetInnerStore()` on every decorator, and additionally via
`IStoreWrapper<T>.GetInnerStoreAs<TInner>()` on the Audit, Timestamp, SoftDelete, Sluggable and Default
decorators, which returns `_innerStore as TInner` (null when the cast fails).

#### Scenario: Reaching the raw store through a multi-level chain

- **Given** a chain Default → Sluggable → SoftDelete → raw store
- **When** `GetInnerStore()` is called on the outermost `AsyncDefaultStoreWrapper`
- **Then** the `AsyncSluggableBulkStoreWrapper` is returned, not the raw store — reaching the raw store requires walking the chain one `GetInnerStore()` call at a time

#### Scenario: Typed access to a mismatched inner store

- **Given** a `TimestampStoreWrapper` whose inner store is an `InMemoryStore<T>`
- **When** `GetInnerStoreAs<DataBaseStore<DB, T>>()` is called
- **Then** null is returned rather than an exception being thrown

#### Scenario: Concurrency decorators expose only the non-generic accessor

- **Given** an `AsyncVersionedStoreWrapper<T>` or `VersionedStoreWrapper<T>`
- **When** the caller attempts `GetInnerStoreAs<TInner>()`
- **Then** the member does not exist — these two decorators implement only the non-generic `IStoreWrapper`, unlike every decorator in `Birko.Data.Patterns.Decorators`, which implements `IStoreWrapper<T>`

### Requirement: Aggregation forwarded with each decorator's scope

The system SHALL make every async bulk decorator a builder chain can contain from this area —
`AsyncAuditBulkStoreWrapper`, `AsyncTimestampBulkStoreWrapper`, `AsyncSoftDeleteBulkStoreWrapper`,
`AsyncSluggableBulkStoreWrapper` and `AsyncDefaultStoreWrapper` — implement `IAsyncAggregatableStore<T>`, and
SHALL answer `AggregateAsync(query, ct)` by forwarding to its inner store through `StoreChain.AggregateThrough`:
unchanged for the Audit, Timestamp, Sluggable and Default decorators, which do not scope reads, and with the
query's filter narrowed by `SoftDeleteFilter.CombineWithNotDeleted(query.Filter)` (via `query.WithFilter`) for
the SoftDelete decorator. When the inner store is not an `IAsyncAggregatableStore<T>`, the call SHALL throw
`NotSupportedException` naming the inner store's type and `T`. The synchronous decorators SHALL NOT implement
aggregation.

#### Scenario: A composed chain still aggregates

- **Given** a chain Default → Sluggable → SoftDelete → Timestamp → raw store, where the raw store implements `IAsyncAggregatableStore<T>`
- **When** the outermost decorator is cast to `IAsyncAggregatableStore<T>` and `AggregateAsync(query)` is called
- **Then** the cast succeeds and each link forwards the query inward, so the raw store aggregates it

#### Scenario: Soft-deleted rows are excluded from an aggregate

- **Given** an `AsyncSoftDeleteBulkStoreWrapper` over an aggregatable store holding three active and two soft-deleted rows, and a query whose `Filter` is null
- **When** `AggregateAsync(query)` is called
- **Then** the inner store receives a copy of the query whose filter is `x => x.DeletedAt == null`, so only the three active rows are aggregated; the caller's query object is not modified

#### Scenario: Inner store without aggregation

- **Given** an `AsyncTimestampBulkStoreWrapper` whose inner store does not implement `IAsyncAggregatableStore<T>`
- **When** `AggregateAsync(query)` is called
- **Then** a `NotSupportedException` is thrown stating that the inner store's type does not support aggregation, so the chain cannot aggregate `T`

### Requirement: Constructor argument validation

The system SHALL throw `ArgumentNullException` from a decorator's constructor when the inner store is null,
and likewise when a required context (`IAuditContext` for the Audit decorators, `IDateTimeProvider` for the
Timestamp and SoftDelete decorators) is null. Because `StoreWrapperBuilder` constructs every decorator through
`Activator.CreateInstance`, that `ArgumentNullException` is observable as such only on direct construction: a
caller of `Build` receives it wrapped in a `TargetInvocationException`, so the parameter name is not on the
top-level exception.

#### Scenario: Null inner store

- **Given** a call to `new TimestampStoreWrapper<IStore<T>, T>(null, clock)`
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming `innerStore` is thrown

#### Scenario: Null clock

- **Given** a call to `new AsyncSoftDeleteStoreWrapper<IAsyncStore<T>, T>(inner, null)`
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming `clock` is thrown

#### Scenario: Null audit context

- **Given** a call to `new AuditStoreWrapper<IStore<T>, T>(inner, null)`
- **When** the constructor runs
- **Then** an `ArgumentNullException` naming `auditContext` is thrown

#### Scenario: Sluggable and Default decorators take no context

- **Given** a call to `new SluggableStoreWrapper<IStore<T>, T>(inner)` or `new DefaultStoreWrapper<IBulkStore<T>, T>(inner)`
- **When** the constructor runs
- **Then** only the inner store is validated — these decorators have no second constructor parameter

#### Scenario: The same validation reached through the builder

- **Given** `T` implements `ITimestamped` and `StoreWrapperBuilder.Build<T>(null)` is called
- **When** `Wrap` invokes `Activator.CreateInstance` for `AsyncTimestampBulkStoreWrapper<IAsyncBulkStore<T>, T>` with the null store as the first constructor argument
- **Then** the constructor's `ArgumentNullException` naming `innerStore` is raised but reaches the caller of `Build` as the `InnerException` of a `TargetInvocationException` — a `catch (ArgumentNullException)` around `Build` does not match

### Requirement: Timestamp stamping on single-entity writes

The system SHALL, on create, set `CreatedAt` and `UpdatedAt` to a single reading of `_clock.UtcNow` and set
`PrevUpdatedAt` to null — except inside `TimestampImportScope` (TASK-187, SH-L309, the user's decision), where the times the
caller set are kept and only a time left at its default is stamped. On update it SHALL set `PrevUpdatedAt` to the **stored**
`UpdatedAt`, read from the inner store before the write (TASK-187, SH-L300, the user's decision; it was the caller's
in-memory value), before overwriting `UpdatedAt` with `_clock.UtcNow`. Deletes SHALL pass through unstamped.

#### Scenario: Create overwrites caller-supplied timestamps

- **Given** an entity whose `CreatedAt` is preset to `2020-01-01` and `PrevUpdatedAt` to a non-null value
- **When** `TimestampStoreWrapper.Create(data)` is called with a clock reading `2026-05-05T08:00:00Z`
- **Then** `CreatedAt` and `UpdatedAt` are both `2026-05-05T08:00:00Z`, `PrevUpdatedAt` is null, and the mutated entity is what reaches the inner store

#### Scenario: Update chains the previous timestamp

- **Given** a stored entity whose `UpdatedAt` is `2026-05-05T08:00:00Z`, updated from a copy whose `UpdatedAt` was never set
  (a DTO)
- **When** `AsyncTimestampStoreWrapper.UpdateAsync(data)` is called with a clock reading `2026-05-05T09:00:00Z`
- **Then** `PrevUpdatedAt` becomes `2026-05-05T08:00:00Z` (the stored value) and `UpdatedAt` becomes `2026-05-05T09:00:00Z`

#### Scenario: An import keeps the source times

- **Given** `using (TimestampImportScope.Begin())` and a new entity whose `CreatedAt` is `2019-03-01`
- **When** it is created
- **Then** `CreatedAt` stays `2019-03-01`; outside the scope, or inside `AuditSuppression`, which still stamps creates, it would
  be the clock's time

#### Scenario: Delete is not timestamped

- **Given** any `ITimestamped` entity
- **When** `TimestampStoreWrapper.Delete(data)` is called
- **Then** the call is forwarded to `_innerStore.Delete(data)` with no timestamp mutation

### Requirement: Timestamp stamping on bulk and filter-based writes

The system SHALL read `_clock.UtcNow` once per bulk or filter-based call and apply that single value to
every affected entity, SHALL capture the stored `UpdatedAt` before applying the caller's `Action<T>` and stamp after it
(bulk entity updates read the stored values in one query), and
SHALL — on the `PropertyUpdate<T>` overload only — append an `UpdatedAt` assignment to a clone of the caller's
`PropertyUpdate<T>` without maintaining `PrevUpdatedAt`. Bulk create and update SHALL materialize the stamped
projection into a list once before handing it to the inner store.

#### Scenario: One clock reading for a whole batch

- **Given** a collection of 100 entities
- **When** `TimestampBulkStoreWrapper.Create(items)` is called
- **Then** all 100 entities receive an identical `CreatedAt` and `UpdatedAt`, taken from one `_clock.UtcNow` read before the projection

#### Scenario: Caller action runs before the timestamp is computed

- **Given** a caller action `item => item.UpdatedAt = DateTime.MinValue`
- **When** `TimestampBulkStoreWrapper.Update(filter, action)` is invoked
- **Then** `PrevUpdatedAt` holds the value that was in storage, captured before the action ran (SH-L300), and `UpdatedAt` is
  then set to the batch `now`

#### Scenario: PropertyUpdate path leaves PrevUpdatedAt untouched

- **Given** a `PropertyUpdate<T>` setting only a business field
- **When** `AsyncTimestampBulkStoreWrapper.UpdateAsync(filter, updates)` is called
- **Then** `updates.Clone().Set(x => x.UpdatedAt, _clock.UtcNow)` is forwarded — the caller's `updates` instance is left without the `UpdatedAt` assignment — and no `PrevUpdatedAt` assignment is added; unlike the `Action<T>` overload, the previous-timestamp chain is not maintained on this path

#### Scenario: Bulk projection is materialized once

- **Given** `TimestampBulkStoreWrapper.Update(items)` where `items` is a lazily enumerable source
- **When** the inner store enumerates the sequence it receives twice
- **Then** each entity was stamped exactly once, because the items were materialized with `ToList()` before the inner call, so
  `PrevUpdatedAt` holds the entity's stored `UpdatedAt` and `UpdatedAt` the batch `now`

### Requirement: Audit stamping

The system SHALL set both `CreatedBy` and `UpdatedBy` to `_auditContext.CurrentUserGuid` on create, set only
`UpdatedBy` on update (leaving `CreatedBy` as-is), and SHALL NOT stamp anything on delete. Inside `AuditPrincipalScope`
(TASK-187, SH-L308, the user's decision) a value the caller set is kept and a null one stamped; outside it the current user
always wins, so an anonymous write cannot choose its own `CreatedBy`.

#### Scenario: Create stamps both audit fields

- **Given** an `IAuditContext` whose `CurrentUserGuid` is a known Guid
- **When** `AuditStoreWrapper.Create(data)` is called
- **Then** `data.CreatedBy` and `data.UpdatedBy` are both that Guid

#### Scenario: Update preserves the creator

- **Given** a stored entity whose `CreatedBy` is user A, and an audit context whose `CurrentUserGuid` is user B
- **When** `AsyncAuditStoreWrapper.UpdateAsync(data)` is called
- **Then** `UpdatedBy` becomes user B and `CreatedBy` is left untouched

#### Scenario: Unauthenticated context stamps null

- **Given** an `IAuditContext` whose `CurrentUserGuid` is null
- **When** an entity is created through the audit decorator
- **Then** `CreatedBy` and `UpdatedBy` are both set to null, overwriting any value the caller had assigned

#### Scenario: A job stamps a system principal inside the principal scope

- **Given** `using (AuditPrincipalScope.Begin())` and an entity whose `CreatedBy` is a system principal, with nobody authenticated
- **When** it is created
- **Then** `CreatedBy` and `UpdatedBy` keep the system principal; a filtered action that does not set `UpdatedBy` is stamped with
  the current user, since the stored value is not the caller's

#### Scenario: Delete is not audited

- **Given** any `IAuditable` entity
- **When** `AuditBulkStoreWrapper.Delete(data)` or `Delete(filter)` is called
- **Then** the call is forwarded unchanged and no audit field is written

### Requirement: Audit stamping overrides caller-supplied audit values on filter-based updates

The system SHALL, on the `Action<T>` filter-update overload, invoke the caller's action first and then
assign `UpdatedBy` — so the decorator's value wins; and SHALL, on the `PropertyUpdate<T>` overload, forward a
clone of the caller's `PropertyUpdate<T>` with an `UpdatedBy` assignment appended, leaving the caller's
instance unmodified.

#### Scenario: Caller action cannot set UpdatedBy

- **Given** a caller action `item => item.UpdatedBy = someOtherUser`
- **When** `AuditBulkStoreWrapper.Update(filter, action)` is called with an audit context for `currentUser`
- **Then** the persisted `UpdatedBy` is `currentUser`, because the decorator's assignment runs after the action

#### Scenario: The caller's PropertyUpdate instance is not mutated

- **Given** a `PropertyUpdate<T> updates` object held by the caller
- **When** `AsyncAuditBulkStoreWrapper.UpdateAsync(filter, updates)` is called
- **Then** the inner store receives `updates.Clone()` with the `UpdatedBy` assignment appended, and `updates` itself carries no `UpdatedBy` (nor, when a Timestamp decorator is also in the chain, `UpdatedAt`) assignment afterwards, so reusing it for a second call stamps afresh

#### Scenario: Bulk audit projection is materialized once

- **Given** `AuditBulkStoreWrapper.Create(items)` or `AsyncAuditBulkStoreWrapper.UpdateAsync(items)` with a lazily enumerable source
- **When** the decorator forwards the batch
- **Then** the stamping projection is materialized with `ToList()` first, so the inner store receives a list whose entities were each stamped once

### Requirement: Writes that are not edits are left unstamped

The system SHALL let the Audit and Timestamp decorators (sync and async, single and bulk) forward an update
without writing `UpdatedBy`, `UpdatedAt` or `PrevUpdatedAt` when it is not an edit: every update — single-entity,
collection, filtered `Action<T>` and filtered `PropertyUpdate<T>` — while an `AuditSuppression.Begin()` scope is
active in the calling async flow, and a filtered `PropertyUpdate<T>` marked `NotAnEdit()` or whose assignments
(at least one) all target properties carrying `[NotAuditedField]`. A `PropertyUpdate<T>` that also assigns an
ordinary property, an entity update outside a scope, and every create SHALL be stamped as usual; the update
itself and the other decorators in the chain SHALL run unchanged. Suppression scopes SHALL follow the async flow
(`AsyncLocal`), nest, and end once however often their handle is disposed (TASK-677).

#### Scenario: A counter column is not an edit

- **Given** an auditable, timestamped entity whose `Hits` property carries `[NotAuditedField]`
- **When** a filtered `PropertyUpdate<T>` that only increments `Hits` passes through the Audit and Timestamp decorators
- **Then** it is forwarded as given, with no `UpdatedBy` or `UpdatedAt` assignment appended

#### Scenario: A mixed update is still stamped

- **Given** a `PropertyUpdate<T>` that increments a `[NotAuditedField]` property and sets an ordinary one
- **When** it passes through the Audit decorator
- **Then** a clone with the `UpdatedBy` assignment appended is forwarded, as for any edit

#### Scenario: A suppression scope leaves entity updates unstamped but stamps creates

- **Given** code running inside `using (AuditSuppression.Begin())`
- **When** it updates one entity and creates another through the Audit and Timestamp decorators
- **Then** the updated entity's `UpdatedBy`, `UpdatedAt` and `PrevUpdatedAt` are left as they were, and the created entity is stamped

#### Scenario: Disposing a scope twice ends it once

- **Given** two nested suppression scopes
- **When** the inner scope's handle is disposed twice
- **Then** `AuditSuppression.IsActive` is still true until the outer scope is disposed

### Requirement: Soft-delete read filtering

The system SHALL exclude entities whose `DeletedAt` is non-null from every read and count path: filter-based
reads and counts by appending `x.DeletedAt == null` via `SoftDeleteFilter.CombineWithNotDeleted`, and
read-by-Guid by fetching the entity and returning null when its `DeletedAt` is non-null.

#### Scenario: Filter-based read of a deleted row

- **Given** a row with `Name == "widget"` and a non-null `DeletedAt`
- **When** `SoftDeleteStoreWrapper.Read(x => x.Name == "widget")` is called
- **Then** the inner store receives the predicate `x => x.Name == "widget" && x.DeletedAt == null` and no entity is returned

#### Scenario: Null filter becomes a not-deleted-only predicate

- **Given** a call to `SoftDeleteBulkStoreWrapper.Read()` (which delegates to `Read(null, null, null, null)`)
- **When** the filter reaches `SoftDeleteFilter.CombineWithNotDeleted(null)`
- **Then** `ExpressionParameterReplacer.AndAlso` returns the right-hand lambda unchanged, so the inner store receives exactly `x => x.DeletedAt == null` instead of a null filter

#### Scenario: Read by Guid of a deleted row still hits storage

- **Given** a soft-deleted row with a known Guid
- **When** `AsyncSoftDeleteStoreWrapper.ReadAsync(guid)` is called
- **Then** the inner store is queried and returns the full entity, which the decorator then discards, returning null — the not-deleted condition is not pushed down on this path

#### Scenario: Count excludes deleted rows

- **Given** three active rows and two soft-deleted rows
- **When** `SoftDeleteStoreWrapper.Count()` is called
- **Then** the inner count is taken over `x => x.DeletedAt == null` and 3 is returned

#### Scenario: Combined predicates share one parameter

- **Given** any user filter combined with the not-deleted condition
- **When** the combination is built
- **Then** it is built with `ExpressionParameterReplacer.AndAlso` (parameter rewriting) rather than `Expression.Invoke`, so the resulting tree contains no `InvocationExpression` and remains translatable by the backend filter parsers

### Requirement: Soft delete converts deletes into updates

The system SHALL, on every delete path of the soft-delete decorators, set `DeletedAt` to `_clock.UtcNow` and
issue an UPDATE against the inner store instead of a delete — using the inner single-entity update for
`Delete(T)`, the inner bulk update for `Delete(IEnumerable<T>)`, and the inner
filter-plus-`PropertyUpdate<T>` update (one native `Set(x => x.DeletedAt, now)`) for `Delete(filter)`. Every
path SHALL also retire a default through `SoftDeleteFilter.Stamp` / `Deletion`: `IsDefault = false` on an
`IDefault`, and `DefaultMarker = null` on an `IDefaultMarker`, in the same write (TASK-638). A row
the inner store already holds as soft-deleted SHALL keep its original `DeletedAt`: the entity-based paths read
the stored state first and skip such rows, and the filter path combines the filter with `DeletedAt == null`.
The entity-based paths SHALL write a stamped memberwise copy of the stored row rather than the caller's instance, so a
column the caller's instance does not carry survives; the caller's instance is stamped too, and an entity with no
stored row is written as given, so the inner store reports the missing key (TASK-821).
`Delete(filter)` SHALL refuse a null filter with `ArgumentNullException` and a filter that reduces to every row
with `WholeTableWriteException` (via `BoundedFilterGuard`; the explicit `x => true` is accepted).

#### Scenario: Entity delete becomes an update

- **Given** an active entity whose row the inner store holds, and a clock reading `2026-06-01T00:00:00Z`
- **When** `SoftDeleteStoreWrapper.Delete(data)` is called
- **Then** `data.DeletedAt` is `2026-06-01T00:00:00Z` and `_innerStore.Update` is invoked with a copy of the stored row stamped `2026-06-01T00:00:00Z` — with no `storeDelegate` forwarded — and no row is physically removed

#### Scenario: Deleting through a partial instance keeps the stored columns (TASK-821)

- **Given** a stored row with a non-null `Body`, and a fresh instance of it carrying only its `Guid` and the fields a view-model repository's `MapToModel` assigns
- **When** it is soft-deleted through `Delete(data)`, `DeleteAsync(data)` or the bulk `Delete(items)` / `DeleteAsync(items)`
- **Then** the inner update writes the stored row with `DeletedAt` set, so `Body` reads back unchanged and a later restore returns the row whole; the instance the inner store returned is not itself modified

#### Scenario: Deleting an entity with no stored row writes the given instance

- **Given** an entity with a `Guid` the inner store does not hold
- **When** `SoftDeleteStoreWrapper.Delete(data)` is called
- **Then** `data` itself is stamped and passed to the inner update, which reports the missing key (`EntityNotFoundException` on the stores that throw it)

#### Scenario: Soft-deleting the default retires it

- **Given** an `IDefaultMarker` + `ISoftDeletable` model whose default row holds `DefaultMarker = true` under a unique index
- **When** it is soft-deleted by entity, by collection or by filter, and another entity is then promoted through the Default decorator
- **Then** the deleted row is stored with `IsDefault = false` and `DefaultMarker = null`, so the promotion is accepted (measured on SQLite, PostgreSQL, MySQL and SQL Server); before, the store refused it with `StoreUniqueViolationException` and the retry could not help, because the Default decorator's probes cannot see the deleted row

#### Scenario: Deleting an already-deleted entity is a no-op

- **Given** an entity whose stored row (read by Guid from the inner store) already has a non-null `DeletedAt`
- **When** `SoftDeleteStoreWrapper.Delete(data)` or `AsyncSoftDeleteStoreWrapper.DeleteAsync(data)` is called
- **Then** the decorator returns without stamping `data.DeletedAt` and without issuing any inner update

#### Scenario: Filter delete stamps only rows that are not already deleted

- **Given** two active rows and one already-deleted row all matching `x => x.CategoryId == c`
- **When** `AsyncSoftDeleteBulkStoreWrapper.DeleteAsync(x => x.CategoryId == c)` is called
- **Then** the inner filter-update predicate is `x => x.CategoryId == c && x.DeletedAt == null` and the update is a `PropertyUpdate<T>` setting `DeletedAt` to the clock reading, so only the two active rows are stamped and the already-deleted row keeps its original `DeletedAt`

#### Scenario: Filter delete without a usable filter is refused

- **Given** a soft-delete bulk decorator
- **When** `Delete(null)` / `DeleteAsync(null)` is called, or `Delete(filter)` with a filter that reduces to every row (other than the explicit `x => true`)
- **Then** an `ArgumentNullException` for `filter` (message: a filtered soft delete on `T` needs a filter) or a `WholeTableWriteException` is thrown, and no inner update is issued

#### Scenario: Entity-collection delete keeps already-deleted rows' instant

- **Given** a collection containing an entity whose stored row's `DeletedAt` is already `2026-01-01`, and one active entity
- **When** `SoftDeleteBulkStoreWrapper.Delete(items)` is called with a clock reading `2026-06-01`
- **Then** one inner read `x => ids.Contains(x.Guid)` returns both stored rows; the deleted one is left out, and only the active entity's stored row, copied and stamped `2026-06-01`, is passed to the inner bulk update, and when no item is active no inner update is issued

#### Scenario: One clock reading per bulk delete

- **Given** a collection of entities
- **When** `SoftDeleteBulkStoreWrapper.Delete(items)` or `Delete(filter)` is called
- **Then** `_clock.UtcNow` is read once and the same instant is written to every affected row

### Requirement: Soft-delete write paths treat a deleted row as not found

The system SHALL force `DeletedAt` to null on every create path (bulk creates materializing the projection
once), and SHALL treat a row the inner store holds as soft-deleted as not found on every entity-based update
path: the single-entity update reads the row by Guid from the inner store and throws
`EntityNotFoundException(typeof(T), data.Guid)` without writing when its `DeletedAt` is non-null; the bulk
update reads which of the batch's Guids are stored as deleted, writes the remaining items (including items with
a null Guid) in one inner bulk update, and then throws `EntityNotFoundException` naming the deleted Guids. The
filter-based update overloads SHALL refuse a null filter with `ArgumentNullException` and a filter that reduces
to every row with `WholeTableWriteException`, and SHALL otherwise combine the filter with `DeletedAt == null`.

#### Scenario: Create clears any deleted marker

- **Given** an entity object whose `DeletedAt` was set to a non-null value
- **When** `AsyncSoftDeleteStoreWrapper.CreateAsync(data)` is called
- **Then** `DeletedAt` is reset to null before the inner create

#### Scenario: Updating a soft-deleted entity is not found

- **Given** a soft-deleted row loaded out-of-band (the decorator's own reads cannot return it), with `data.DeletedAt` set back to null by the caller
- **When** `SoftDeleteStoreWrapper.Update(data)` or `AsyncSoftDeleteStoreWrapper.UpdateAsync(data)` is called
- **Then** an `EntityNotFoundException` naming the entity's Guid is thrown, no inner update is issued, and the row stays soft-deleted

#### Scenario: Bulk update writes the live items and reports the deleted ones

- **Given** a batch of two entities, A active and B soft-deleted in storage
- **When** `SoftDeleteBulkStoreWrapper.Update(items)` or `AsyncSoftDeleteBulkStoreWrapper.UpdateAsync(items)` is called
- **Then** the inner bulk update receives only A, and afterwards an `EntityNotFoundException` naming B's Guid is thrown

#### Scenario: Filter-based update excludes deleted rows

- **Given** an already-deleted row matching the caller's filter
- **When** `SoftDeleteBulkStoreWrapper.Update(filter, updateAction)` or `Update(filter, updates)` is called
- **Then** the predicate is combined with `DeletedAt == null` and the deleted row is not modified

#### Scenario: Filter-based update without a filter is refused

- **Given** a soft-delete bulk decorator
- **When** `Update(null, updateAction)` or `UpdateAsync(null, updates)` is called
- **Then** an `ArgumentNullException` for `filter` is thrown (message: a filtered soft update on `T` needs a filter) and the inner store is not called

#### Scenario: No escape hatch for reading deleted rows

- **Given** a soft-delete decorator wrapping a store
- **When** a caller needs to list soft-deleted rows
- **Then** no member of the decorator can return them — the not-deleted condition is unconditional on all read/count paths and the caller must reach the inner store via `GetInnerStore()`

### Requirement: Soft-delete decorators are recognisable below the Patterns layer

The system SHALL declare the marker interface `ISoftDeleteStoreWrapper : IStoreWrapper` in the
`Birko.Data.Stores` namespace (moved from `Birko.Data.Patterns` in TASK-698), with no members of its own, and
SHALL implement it on `SoftDeleteStoreWrapper` and `AsyncSoftDeleteStoreWrapper` — and so, by inheritance, on
`SoftDeleteBulkStoreWrapper` and `AsyncSoftDeleteBulkStoreWrapper` — so that code which cannot reference
`Birko.Data.Patterns` can tell that a chain hides soft-deleted rows. The Sluggable decorators SHALL look for it
on their immediate inner store only (one hop).

#### Scenario: A soft-delete chain is detected through the Stores namespace

- **Given** an `AsyncSoftDeleteBulkStoreWrapper<IAsyncBulkStore<T>, T>`
- **When** a caller in a project referencing only `Birko.Data.Stores` tests `store is Birko.Data.Stores.ISoftDeleteStoreWrapper`
- **Then** the test succeeds, and `GetInnerStore()` on it returns the store that also sees soft-deleted rows

#### Scenario: Only the immediate inner store is inspected by the slug probe

- **Given** a Sluggable decorator whose inner store is some other decorator wrapping a soft-delete decorator
- **When** the Sluggable decorator chooses where to probe (`SlugProbe`)
- **Then** its immediate inner store is not an `ISoftDeleteStoreWrapper`, so the probe asks that inner store and reads through the soft-delete filter

### Requirement: Slug normalization

The system SHALL normalize slug source text in `SlugGenerator.Normalize` by lowercasing with the invariant
culture, stripping Unicode non-spacing marks, replacing each whitespace character, em dash, en dash,
underscore or forward slash with a hyphen, deleting every remaining character outside `[a-z0-9-]`,
collapsing runs of two or more hyphens into one, and trimming leading and trailing hyphens; and SHALL
return `string.Empty` for a null, empty or whitespace-only input.

#### Scenario: Accented multi-word title

- **Given** the input `"Príklad — Ťažký Názov"`
- **When** `Normalize` is called
- **Then** `"priklad-tazky-nazov"` is returned

#### Scenario: Punctuation is deleted, not hyphenated

- **Given** the input `"Widget v2.0 (new!)"`
- **When** `Normalize` is called
- **Then** the `.`, `(`, `)` and `!` characters are removed rather than converted to hyphens, yielding `"widget-v20-new"`

#### Scenario: Underscores and slashes become hyphens

- **Given** the input `"a_b/c d"`
- **When** `Normalize` is called
- **Then** `"a-b-c-d"` is returned

#### Scenario: Non-Latin script normalizes to empty

- **Given** the input `"Пример"` or `"製品"`
- **When** `Normalize` is called
- **Then** every character is stripped by the `[^a-z0-9\-]` filter and `string.Empty` is returned

#### Scenario: Whitespace-only input

- **Given** the input `"   "` or null
- **When** `Normalize` is called
- **Then** `string.Empty` is returned

### Requirement: Slug uniqueness suffixing

The system SHALL, in `SlugGenerator.EnsureUnique` / `EnsureUniqueAsync`, substitute the `fallback` value
(default `"item"`) when the base slug is empty, then probe the caller-supplied `isSlugTaken` predicate and,
while it reports the candidate taken, append an incrementing numeric suffix that starts at `2`.

#### Scenario: First collision produces suffix 2

- **Given** `"widget"` is already taken and `"widget-2"` is free
- **When** `EnsureUnique("widget", isTaken)` is called
- **Then** `"widget-2"` is returned — the suffix counter is incremented before first use, so `"widget-1"` is never produced

#### Scenario: Repeated collisions walk upward

- **Given** `"widget"`, `"widget-2"` and `"widget-3"` are all taken
- **When** `EnsureUnique("widget", isTaken)` is called
- **Then** `"widget-4"` is returned

#### Scenario: Empty base slug falls back

- **Given** a base slug of `string.Empty` and nothing taken
- **When** `EnsureUnique("", isTaken)` is called with the default fallback
- **Then** `"item"` is returned

#### Scenario: Suffixed candidates are not re-normalized

- **Given** a fallback that is taken
- **When** the suffix is appended
- **Then** the candidate is composed as `$"{baseSlug}-{suffix}"` directly, without a further `Normalize` pass

### Requirement: Slug resolution on writes

The system SHALL, before every single-entity create and update, choose the slug source as the entity's own
`Slug` when it is not null-or-whitespace and otherwise `GetSlugSource()`, normalize it, and resolve
uniqueness by reading the inner store with the predicate `entity => entity.Slug == slug` on create and
`entity => entity.Slug == slug && entity.Guid != excludeId` on update (the excluded id being the entity's own
`Guid`), treating a candidate as taken whenever that read returns any row. A candidate for which the entity's `ISluggable.IsReservedSlug(candidate)`
returns true SHALL also be treated as taken, before the inner store is probed; the interface's default
implementation reserves nothing.

#### Scenario: Slug derived from the source when unset

- **Given** an entity with `Slug` null and `GetSlugSource()` returning `"Wireless Mouse"`
- **When** `SluggableStoreWrapper.Create(data)` is called and no row holds that slug
- **Then** `data.Slug` is set to `"wireless-mouse"` before the inner create

#### Scenario: Explicit slug wins over the source

- **Given** an entity with `Slug = "Custom Slug"` and `GetSlugSource()` returning `"Wireless Mouse"`
- **When** the entity is created
- **Then** the slug is normalized from the explicit value to `"custom-slug"`; `GetSlugSource()` is not consulted

#### Scenario: An entity keeps its own slug on update

- **Given** a stored entity with `Slug = "widget"` and the same Guid
- **When** `AsyncSluggableStoreWrapper.UpdateAsync(data)` is called with `data.Slug` still `"widget"`
- **Then** the probe's filter excludes the entity's own Guid, so it returns no row, the candidate is not considered taken and the slug stays `"widget"` with no suffix

#### Scenario: An existing duplicate is seen on update

- **Given** two stored rows, the entity's own and another, both holding `Slug = "widget"`
- **When** the entity is updated with `Slug` still `"widget"`
- **Then** the probe `Slug == "widget" && Guid != ownGuid` returns the other row, so `"widget"` is taken and the entity is moved to `"widget-2"` (or the next free suffix)

#### Scenario: Unresolvable source falls back

- **Given** an entity with `Slug` null and `GetSlugSource()` returning null
- **When** the entity is created
- **Then** the base slug normalizes to empty and the resolved slug is `"item"` (or `"item-2"`, `"item-3"`, … if already taken)

#### Scenario: A reserved slug is de-duplicated like a taken one

- **Given** an entity whose `GetSlugSource()` returns `"Facets"` and whose `IsReservedSlug` returns true for `"facets"`, and no stored row holding `"facets"` or `"facets-2"`
- **When** the entity is created through `SluggableStoreWrapper` or `AsyncSluggableStoreWrapper`
- **Then** `IsReservedSlug` receives the normalized candidate `"facets"`, reports it taken without a store probe, and the resolved slug is `"facets-2"`

### Requirement: Slug batch uniqueness tracking

The system SHALL materialize a bulk slug write's source collection exactly once before mutating it, resolve
each item's slug sequentially against the shared inner store, and — for create and update on both
`AsyncSluggableBulkStoreWrapper` and `SluggableBulkStoreWrapper` — additionally treat a slug already claimed
earlier in the same batch as taken using an `OrdinalIgnoreCase` set.

#### Scenario: Two new items with the same title get distinct slugs

- **Given** a batch of two entities both resolving to base slug `"widget"`, with no existing row holding it
- **When** `SluggableBulkStoreWrapper.Create(items)` or `AsyncSluggableBulkStoreWrapper.CreateAsync(items)` is called
- **Then** the first receives `"widget"` and the second, blocked by the in-batch set, receives `"widget-2"`

#### Scenario: In-batch collision is case-insensitive

- **Given** a batch where one item resolves to `"widget"` and a later item's inner-store probe would pass
- **When** the batch is created
- **Then** the tracking set built with `StringComparer.OrdinalIgnoreCase` still reports the candidate taken

#### Scenario: Batch update tracks in-batch slugs, sync and async alike

- **Given** a batch of two existing entities with different Guids, both re-resolving to base slug `"widget"`, and no other row holding that slug
- **When** `AsyncSluggableBulkStoreWrapper.UpdateAsync(items)` or `SluggableBulkStoreWrapper.Update(items)` is called
- **Then** the first keeps `"widget"` and the second gets `"widget-2"`

#### Scenario: Lazy source is materialized before mutation

- **Given** a lazily projected `IEnumerable<T>` that yields fresh object instances on each enumeration
- **When** a bulk slug create or update is invoked
- **Then** the source is materialized via `data as IReadOnlyList<T> ?? data.ToList()` first, so the slug-mutated instances are the ones handed to the inner store

#### Scenario: Slug resolution failure aborts the write

- **Given** a batch whose second item's inner-store probe throws
- **When** `AsyncSluggableBulkStoreWrapper.UpdateAsync(items)` is called
- **Then** the exception propagates from the sequential `await` loop and `_innerStore.UpdateAsync` is never reached

#### Scenario: Filter-based writes bypass slug resolution

- **Given** a `PropertyUpdate<T>` or `Action<T>` that assigns `Slug`
- **When** `SluggableBulkStoreWrapper.Update(filter, updates)` or `Update(filter, updateAction)` is called
- **Then** the call is forwarded to the inner store verbatim, with no normalization and no uniqueness check

### Requirement: Slug write retried on a unique-index refusal

The system SHALL, when the inner store refuses a slug decorator's create or update with
`StoreUniqueViolationException`, re-resolve the slug and write again, up to `MaxSlugAttempts` (5) writes in
total, but only while the refusal is attributable to the slug: a row other than the written entity's Guid now
holds the entity's resolved slug (for a batch, any item's). A batch create SHALL additionally be retried only
while no item of the batch (by non-null Guid) is stored. Otherwise — the slug is free, the attempts are spent,
or part of a batch create is stored — the `StoreUniqueViolationException` SHALL propagate. Batch updates are
retried even when partly applied. Without a unique index on the slug the store never refuses, and two
concurrent writers can still both resolve the same slug.

#### Scenario: A concurrent writer took the slug

- **Given** an inner store with a unique index on `Slug`, and a concurrent writer that stores `"widget"` between this create's probe and its write
- **When** `SluggableStoreWrapper.Create(data)` or `AsyncSluggableStoreWrapper.CreateAsync(data)` is called for an entity resolving to `"widget"`
- **Then** the first inner create is refused, the probe finds `"widget"` held by another row, the slug is re-resolved to `"widget-2"` and the second inner create succeeds

#### Scenario: A refusal for another key surfaces at once

- **Given** an inner store that refuses a create with `StoreUniqueViolationException` for a unique key other than the slug, while no other row holds the resolved slug
- **When** the entity is created through the slug decorator
- **Then** the exception propagates after one write, with no retry

#### Scenario: Retries are bounded

- **Given** an inner store that refuses every write while some other row keeps holding each newly resolved slug
- **When** the entity is created through the slug decorator
- **Then** the fifth refusal propagates as `StoreUniqueViolationException`

#### Scenario: A partly stored batch create is not retried

- **Given** `AsyncSluggableBulkStoreWrapper.CreateAsync(items)` whose inner collection create stored some items before being refused
- **When** the refusal is handled
- **Then** the count of stored batch Guids is non-zero, so the exception propagates rather than creating those items twice

### Requirement: Single-default enforcement

The system SHALL, whenever an entity is written with `IsDefault == true` through the Default decorator's
single-entity create, update or save path, first read all rows matching `e => e.IsDefault` from the inner
store, clear the flag on every row whose `Guid` differs from the written entity's (a null written `Guid`
excluding nothing), and write those cleared rows back as a bulk update — skipping the write entirely when no
other default exists.

#### Scenario: Promoting a new default demotes the old one

- **Given** exactly one stored row with `IsDefault = true`
- **When** an entity with `IsDefault = true` is created through `DefaultStoreWrapper.Create`
- **Then** the stored row's `IsDefault` is set to false and persisted via `_innerStore.Update(toUpdate)`, then the new entity is created

#### Scenario: No existing default means no corrective write

- **Given** no stored row has `IsDefault = true`
- **When** an entity with `IsDefault = true` is created
- **Then** `UnsetOtherDefaults` finds an empty candidate list and returns without calling the inner update

#### Scenario: Writing a non-default entity triggers nothing

- **Given** an entity with `IsDefault = false`
- **When** it is created or updated through the Default decorator
- **Then** no probe read is issued and no other row is modified

#### Scenario: Single-result reads bypass the bulk Read overload

- **Given** the Default decorator wrapping an `IBulkStore<T>`, where the bulk `Read(filter, orderBy, limit, offset)` hides the single-result `Read(filter)`
- **When** `DefaultStoreWrapper.Read(guid)` or `Read(filter)` is called
- **Then** the inner store is explicitly cast to `IReadStore<T>` (async: `IAsyncReadStore<T>`) so the single-entity overload is reached and a `T?` is returned

### Requirement: Default-flag collapsing on batch writes

The system SHALL, when a batch write contains more than one entity with `IsDefault == true`, clear the flag
on all but the LAST such entity in enumeration order, SHALL run the corrective clearing pass only when the
batch keeps a default, and on batch update SHALL exclude every non-null Guid present in the batch from the
corrective clearing pass and hand the inner store the batch ordered non-defaults first.

#### Scenario: Three defaults in one create batch

- **Given** a batch of five entities of which the 1st, 3rd and 5th have `IsDefault = true`
- **When** `DefaultStoreWrapper.Create(items)` is called
- **Then** the 1st and 3rd entities have `IsDefault` set to false, stored defaults are cleared, and only the 5th is persisted as default

#### Scenario: A batch without a default clears nothing

- **Given** a create or update batch in which no entity has `IsDefault = true`
- **When** it is written through the Default decorator
- **Then** no stored default is read or cleared and the batch is forwarded to the inner store

#### Scenario: Batch update protects its own rows

- **Given** a batch update containing rows A, B and C where B and C are marked default
- **When** `DefaultStoreWrapper.Update(items)` is called
- **Then** B is demoted, C stays default, and `UnsetOtherDefaults(C.Guid, {A,B,C})` clears only stored defaults outside the batch — A and B are not written twice by the corrective pass — and the inner update receives A and B before C

#### Scenario: Create-batch exclusion uses a null Guid

- **Given** `Create(items)` calling `UnsetOtherDefaults(null)`
- **When** the candidate list is evaluated with `excludeGuid == null`
- **Then** nothing is excluded, so an existing default row whose `Guid` is null is cleared like any other; likewise a null Guid in a batch update's exclusion set protects no stored row

### Requirement: Default marker kept in step and refused promotions retried

The system SHALL, for an entity implementing `IDefaultMarker`, set `DefaultMarker` to `true` when `IsDefault`
is true and to `null` otherwise (never `false`) on every entity the Default decorators write — the written
entity or batch, and every row the corrective pass demotes. When the inner store refuses a write with
`StoreUniqueViolationException` while the written entity (or the batch's kept default) is a default and some
other stored row is still `IsDefault`, the system SHALL clear the other defaults again and repeat the write,
up to `MaxDefaultAttempts` (5) writes, so the last writer wins; a refusal while no other default is stored,
for a non-default write, or after the attempts are spent SHALL propagate. A batch create SHALL be retried only
while no item of the batch (by non-null Guid) is stored. Without a unique index over the marker, or on a store
that enforces none, concurrent promotions can still both store a default.

#### Scenario: Marker follows the flag

- **Given** a `T : IDefaultMarker` with one stored default row
- **When** a new entity with `IsDefault = true` is created through `AsyncDefaultStoreWrapper.CreateAsync`
- **Then** the demoted row is written with `IsDefault = false` and `DefaultMarker = null`, and the new entity with `DefaultMarker = true`

#### Scenario: Concurrent promotion refused by the unique index, then retried

- **Given** a `T : IDefaultMarker` under a unique index on `DefaultMarker`, and a concurrent writer that stores another default between this write's clearing pass and its write
- **When** `DefaultStoreWrapper.Update(data)` is called with `data.IsDefault = true`
- **Then** the first inner update is refused, another default is found stored, the clearing pass runs again and demotes it, and the second inner update stores `data` as the only default

#### Scenario: A refusal for another key surfaces at once

- **Given** an inner store that refuses the write with `StoreUniqueViolationException` while no other default is stored
- **When** an entity with `IsDefault = true` is created through the Default decorator
- **Then** the exception propagates after one write, with no retry

### Requirement: A refusal whose re-check fails surfaces typed

The system SHALL run the read that decides whether a slug or default decorator retries a refused write (the
slug probe, the other-default read, the batch's stored-items count) through
`StoreException.ProbeAfterRefusal` / `ProbeAfterRefusalAsync`. When that read throws anything but an
`OperationCanceledException`, the system SHALL throw a new `StoreUniqueViolationException` whose message appends
the read's message and whose inner exception is the original refusal, and SHALL NOT retry. An
`OperationCanceledException` SHALL propagate unchanged. `StoreException.UnretryableUniqueViolation(violation, null)`
SHALL rethrow the original refusal itself. The sync decorators SHALL run the read in the catch body, not in an
exception filter (TASK-685).

#### Scenario: PostgreSQL retries inside a savepoint

- **Given** a slug or default decorator writing inside a caller's `SqlUnitOfWork` on PostgreSQL, and another connection that commits the conflicting row after the decorator's first probe
- **When** the decorator's write is refused
- **Then** the write, run through `RetryableWrite`, is rolled back to its savepoint, the re-check sees the other row, the retry stores the entity, and the transaction commits, sync and async alike (TASK-694; before, the re-check failed with `25P02`)

#### Scenario: Only a write the decorator retries takes a savepoint

- **Given** the slug and default decorators over a store implementing `IRetryableWriteStore`
- **When** they create or update, single or batch, and one attempt is refused
- **Then** each attempt's write that can still be retried runs through `RunRetryable` / `RunRetryableAsync` once: not the last attempt, not a default decorator write that promotes no default, and not the demotions written before a promotion (those run as is, `RetryableWrite.Run(null, …)`)

#### Scenario: A retried write is declared for the flow, except on the last attempt

- **Given** a slug or default decorator writing an attempt that can still be retried
- **When** it hands the write to `RetryableWrite.Run` / `RunAsync` with its inner store as the `store` argument
- **Then** `RetryableWrite.IsDeclared` is true while the write runs (sync: restored afterwards; async: set inside the async method so it flows into the write and never back to the caller), so a participant beneath — such as a joined localized write boundary — leaves the caller's transaction committable when the write fails; on the caller's last attempt the decorator passes `store: null`, the write runs as is, and nothing is declared (TASK-697)

#### Scenario: MySQL's snapshot hides the other writer

- **Given** the same race on MySQL
- **When** the decorator re-checks inside the transaction
- **Then** the REPEATABLE READ snapshot finds nothing, and the original `StoreUniqueViolationException` propagates without a read failure in its message

#### Scenario: SQL Server retries in place

- **Given** the same race on SQL Server
- **When** the decorator re-checks inside the transaction
- **Then** the READ COMMITTED read sees the other row, the slug becomes `widget-2` (or the other default is demoted), and the transaction commits

#### Scenario: A cancelled re-check is not a refusal

- **Given** a refused write whose re-check throws `OperationCanceledException`
- **When** the decorator handles the refusal
- **Then** the `OperationCanceledException` propagates

### Requirement: Default-flag enforcement on filter-based updates

The system SHALL enforce the single-default invariant on the `Action<T>` filter-update overload — sync and
async alike — by reading the matched rows from the inner store, applying the action to each, and writing them
back through the decorator's own batch update (one collection write, with batch collapsing, the clearing pass,
the marker and the retry), issuing no write when nothing matched. The `PropertyUpdate<T>` overload SHALL take
the same path (applying the update to each read row) when one of its assignments targets `IsDefault`, and
SHALL otherwise be forwarded to the inner store natively. The `Action<T>` path SHALL refuse a null filter with
`ArgumentNullException` and a filter that reduces to every row with `WholeTableWriteException`, whose message
directs the caller to a filter that names the rows or an explicit `x => true`, and states that the decorator has
no all-rows method (TASK-330: it named `UpdateAll(updateAction)` / `UpdateAllAsync(updateAction)`, which the
Default decorators do not offer).

#### Scenario: PropertyUpdate setting IsDefault on many rows leaves one default

- **Given** a `PropertyUpdate<T>` with `Set(x => x.IsDefault, true)` and a filter matching four rows
- **When** `AsyncDefaultStoreWrapper.UpdateAsync(filter, updates)` or `DefaultStoreWrapper.Update(filter, updates)` is called
- **Then** the four rows are read, the update is applied to each in memory, and the batch update keeps only the last of them as default, clearing every other stored default

#### Scenario: PropertyUpdate not touching IsDefault stays native

- **Given** a `PropertyUpdate<T>` that assigns only a business field
- **When** it is applied through the Default decorator with a filter
- **Then** the call is forwarded to the inner store's `Update(filter, updates)` verbatim, with no read

#### Scenario: Action overload reads, applies, then writes once

- **Given** a filter matching three rows and an action setting `IsDefault = true`
- **When** `AsyncDefaultStoreWrapper.UpdateAsync(filter, updateAction, ct)` or `DefaultStoreWrapper.Update(filter, updateAction)` is called
- **Then** the rows are first read via the inner bulk read with that filter, the action is applied to each, and one decorator batch update writes them — so only the last matched row remains default

#### Scenario: Filtered default update without a filter is refused

- **Given** the Default decorator
- **When** `Update(null, updateAction)` is called
- **Then** an `ArgumentNullException` for `filter` is thrown and nothing is read or written

### Requirement: Optimistic concurrency version stamping

The system SHALL set `Version` to `1` on every create through the versioned decorators, regardless of the
value the caller supplied.

#### Scenario: Create resets a caller-supplied version

- **Given** an entity with `Version = 47`
- **When** `VersionedStoreWrapper.Create(data)` is called
- **Then** `data.Version` is `1` when the inner store receives it

### Requirement: Optimistic concurrency conflict detection

The system SHALL, before forwarding an update, read the stored entity by `data.Guid ?? Guid.Empty`, throw
`EntityNotFoundException(typeof(T), data.Guid)` when no row was found, and throw
`ConcurrentUpdateException(typeof(T), guid, data.Version)` when the stored `Version` differs from
`data.Version`; and SHALL otherwise increment `data.Version` before forwarding, restoring the previous value if
the inner update throws. This check is a non-atomic read-check-write at the decorator level.

#### Scenario: Matching version proceeds and increments

- **Given** a stored entity with `Version = 3` and an in-memory copy with `Version = 3`
- **When** `AsyncVersionedStoreWrapper.UpdateAsync(data)` is called
- **Then** `data.Version` becomes `4` and the inner update is issued

#### Scenario: Stale version is rejected

- **Given** a stored entity whose `Version` has advanced to `4` and an in-memory copy with `Version = 3`
- **When** `UpdateAsync(data)` is called
- **Then** a `ConcurrentUpdateException` is thrown whose `EntityType` is `typeof(T)`, `EntityGuid` is the entity's Guid, `ExpectedVersion` is `3`, and whose message reads `Concurrency conflict on {TypeName} (Id: {guid}). Expected version 3 but the entity has been modified.`; `data.Version` is left at `3` and no inner update is issued

#### Scenario: Missing row is not found

- **Given** an entity whose Guid no longer exists in storage (or whose `Guid` is null, so `Guid.Empty` is read)
- **When** `Update` / `UpdateAsync` is called
- **Then** an `EntityNotFoundException` for `typeof(T)` naming `data.Guid` is thrown rather than the update silently proceeding, and `data.Version` is unchanged

#### Scenario: A failed inner write restores the version

- **Given** an inner store whose update throws
- **When** `UpdateAsync(data)` is called with a matching version `3`
- **Then** the inner exception propagates and `data.Version` is back at `3`, matching storage, so a retry is not a conflict

#### Scenario: Concurrent updaters can both pass the check

- **Given** two callers holding the same `Version = 3` copy
- **When** both invoke `UpdateAsync` and their reads interleave before either write lands
- **Then** both reads observe `Version = 3`, both checks pass, and both writes proceed — the decorator narrows but does not close the lost-update window, since the expected version is not part of the inner store's update predicate

#### Scenario: Deletes are not version-checked

- **Given** a stale in-memory copy of an entity
- **When** `Delete` / `DeleteAsync` is called on the versioned decorator
- **Then** the call is forwarded to the inner store unchanged with no version comparison

### Requirement: Save routing and return value

The system SHALL route every decorator's `Save`/`SaveAsync` through the shared `StoreSave.Save` /
`StoreSave.SaveAsync` helper, passing the decorator's own create and update (the Default decorators pass
the inner store's create and update instead). The helper SHALL return `Guid.Empty` for a null entity,
SHALL treat a null or `Guid.Empty` `Guid` as "create" and return the value the create produced, and SHALL
otherwise run the update and return the entity's `Guid` — except that when the update throws an
`EntityNotFoundException` whose `Guids` contain that Guid, it SHALL create the entity under that Guid and
return the create's value. The caller's store delegate SHALL be wrapped so it runs at most once across an
update that missed and the create that follows it.

#### Scenario: Save with an empty Guid creates

- **Given** an entity whose `Guid` is `Guid.Empty`
- **When** `SluggableStoreWrapper.Save(data)` is called
- **Then** the decorator's own `Create` path runs (slug resolved) and the inner create's Guid is returned

#### Scenario: Save with a populated Guid updates

- **Given** an entity with a non-empty `Guid`
- **When** `AsyncTimestampStoreWrapper.SaveAsync(data)` is called
- **Then** the decorator's `UpdateAsync` path runs, stamping `PrevUpdatedAt`/`UpdatedAt`

#### Scenario: Async audit/timestamp/soft-delete Save returns the created Guid

- **Given** an inner store that returns a newly generated Guid from `CreateAsync` without assigning it to the passed entity
- **When** `AsyncAuditStoreWrapper.SaveAsync(data)`, `AsyncTimestampStoreWrapper.SaveAsync(data)` or `AsyncSoftDeleteStoreWrapper.SaveAsync(data)` is called with `data.Guid == null`
- **Then** the inner create's Guid is returned, exactly as the synchronous `AuditStoreWrapper.Save`, `TimestampStoreWrapper.Save` and `SoftDeleteStoreWrapper.Save` return it for the same input

#### Scenario: Save of an unstored Guid creates it

- **Given** an entity with a non-empty `Guid` that no stored row holds, and an inner store whose update throws `EntityNotFoundException` naming that Guid
- **When** `TimestampStoreWrapper.Save(data)` is called
- **Then** the decorator's `Update` runs and misses, then its `Create` runs under the same Guid (re-stamping `CreatedAt`/`UpdatedAt` and clearing `PrevUpdatedAt`), and the create's Guid is returned; a store delegate passed to `Save` is applied at most once

#### Scenario: Versioned Save of an unstored Guid creates it

- **Given** an `IVersioned` entity with a non-empty `Guid` that no stored row holds
- **When** `VersionedStoreWrapper.Save(data)` or `AsyncVersionedStoreWrapper.SaveAsync(data)` is called
- **Then** the versioned update throws `EntityNotFoundException` naming that Guid, `StoreSave` catches it and runs the versioned create, so the entity is created under that Guid with `Version = 1` and the create's Guid is returned

#### Scenario: Save of a soft-deleted entity is refused; Restore brings it back

- **Given** an entity with a non-empty `Guid` whose stored row is soft-deleted
- **When** `SoftDeleteStoreWrapper.Save(data)` or `AsyncSoftDeleteStoreWrapper.SaveAsync(data)` is called
- **Then** `EntitySoftDeletedException` (a `StoreException`, not an `EntityNotFoundException`, which `StoreSave` would
  read as "create it") is thrown naming the Guid, and nothing is written. `Restore(data)` / `RestoreAsync(data)` clears
  `DeletedAt` and writes the entity as it stands; it throws `EntityNotFoundException` when no row holds the Guid and
  simply writes a live one (TASK-649, user's decision 2026-10-17). Measured before: `StoreSave` fell through to a
  create of the same Guid, refused on InMemory, SQLite and PostgreSQL as a duplicate key ("use Update or Save")

#### Scenario: A bulk update names its soft-deleted and its missing items together

- **Given** a soft-delete bulk update of one soft-deleted entity and one the store never held
- **When** the inner bulk update reports the missing one with `EntityNotFoundException`
- **Then** the decorator rethrows one `EntityNotFoundException` naming both Guids; before TASK-649 the soft-deleted one
  was lost

#### Scenario: Default decorator's Save bypasses its own Create/Update

- **Given** an entity with `IsDefault = true` and a null `Guid`
- **When** `AsyncDefaultStoreWrapper.SaveAsync(data)` is called
- **Then** `UnsetOtherDefaultsAsync(data.Guid)` runs and then `_innerStore.CreateAsync` is called directly, so the decorator's own `CreateAsync` (and its second probe) is not re-entered

### Requirement: A deep diff between two entity states, and applying it

`EntityDiffer.Compute(before, after)` SHALL list each changed field with its old and new value (TASK-1081, FEATURE-025
D6, D4), each `FieldChange` carrying a path (property names; `[key]` for a list item matched by identity) and a kind. A
nested object SHALL be followed field by field, and set whole when it appears or disappears. A list of items with an
identity (a `[DiffKey]` property, else a `Guid`) SHALL be matched by it: `ItemAdded` (with its index), `ItemRemoved`,
field changes under `[key]`, and `ItemsReordered` when the kept items changed order. A list of plain values SHALL be a
set: `ValueAdded` / `ValueRemoved`, a reorder alone being no change; marked `[DiffOrdered]`, a list of objects without
a complete distinct identity, a list of lists and a dictionary SHALL be set whole. `Version`, `CreatedAt`, `UpdatedAt`
and `PrevUpdatedAt` SHALL never count, at any depth; nothing real changed SHALL be an empty diff.
`EntityDiffer.Apply(state, diff)` SHALL apply a diff to a copy (removals, reorder, then additions at their index), so
`Apply(before, Compute(before, after))` equals `after`, a plain-value list up to its order. The diff SHALL survive the
framework serializer: values arriving in the serializer's own form are converted to the member's type through it.

#### Scenario: An inserted item is one addition

- **Given** officers A, B, C with Guids, and a new officer inserted first, B removed and C's role changed
- **When** the two states are diffed
- **Then** the diff is `Officers ItemRemoved`, `Officers ItemAdded` (index 0) and `Officers[C].Role Set`, not every later
  item changed

#### Scenario: Apply reproduces the new state

- **Given** 500 generated pairs of states (scalars, nested objects, keyed, plain, ordered and unkeyed lists, a dictionary,
  an array)
- **When** each diff is serialized, read back and applied to the old state
- **Then** the result equals the new state

### Requirement: A command sent through the mediator names its events

With `AddCommandCauses()` registered, `CommandCauseBehavior` SHALL run every `ICommand` / `ICommand<T>` inside a cause named
after the command's type (TASK-1087, FEATURE-025 D8, D9), its parameters only the command's `[RecordInCause]` properties as
invariant text and its context the command's full type name; an unmarked property SHALL never be recorded. Queries SHALL pass
through without a cause. Without the step, events SHALL be unchanged.

#### Scenario: A rename command names its update

- **Given** the step registered, and `RenameAccount { [RecordInCause] AccountId, [RecordInCause] NewName, Password }`
- **When** it is sent and its handler updates the account through an event-sourcing wrapper
- **Then** the update event's type is `RenameAccount` and its cause records `AccountId` and `NewName`, never the password

### Requirement: Writes inside a named cause carry it

`EventCauseScope.Begin(name, parameters, context)` SHALL open a cause around a block of writes (TASK-1086, FEATURE-025 D8,
D11), refusing an empty name. Every event a wrapper writes inside it (create, full, diff or snapshot update, delete; sync and
async) SHALL have the cause's name as its type and metadata holding the payload kind, the operation and the cause; outside
every scope events SHALL be unchanged. The cause SHALL flow across awaits and into work started inside the scope; scopes
nest, the innermost wins, and disposing one restores the cause around it. Parallel flows keep their own causes.

#### Scenario: An import batch names its events

- **Given** `using (EventCauseScope.Begin("RPO import", { batch: 42 }, { file: rpo.csv }))` around an update and a delete
- **When** the history is read
- **Then** both events have the type `RPO import`, their metadata holds `updated` / `deleted` and the cause's parameters and
  context, and a rebuild still sees the delete

### Requirement: Each run of a cause has an id, and its events are read back by it

Every cause SHALL get an id when it opens (`Begin(..., id)`, or a new one; an empty id is refused) and a start time from the
given clock (the system clock by default); both SHALL be recorded in the cause in event metadata, and a nested cause SHALL
have its own id (TASK-1164, FEATURE-025 D13). Metadata written before then SHALL read with no id and no start time.
`EventCauseReader.ReadCause` / `ReadCauseAsync(cause)` (or `(causeId, startedAt)`) SHALL return, on any event store, the events
whose cause has that id, read through the store's `ReadAllFrom` from one second (`Slack`) before the start, so each
aggregate's events are in version order; a cause with no id or start time SHALL be refused. Each command run through the
CQRS cause step is a run of its own.

#### Scenario: Two runs of one import told apart

- **Given** two runs of `RPO import` writing to two aggregates, an event outside any cause, and an event whose cause has no id
- **When** the first run's cause is read back
- **Then** exactly its three events return, each aggregate's in version order

### Requirement: An entity is rebuilt from its events, from the latest full state

`EntityRebuilder.Rebuild<T>(events, toVersion)` and the wrappers' `Rebuild` / `RebuildAsync(id, toVersion)` SHALL rebuild
an entity from the events a wrapper wrote (TASK-1085, FEATURE-025 D2): in version order up to `toVersion`, a full or
snapshot event replaces the state, a diff is applied, a delete clears it; the work starts at the latest full state. The
result SHALL be null when the entity did not exist at that version. A stream starting with a diff, or a diff with no state
before it, SHALL be refused by name. In change mode an update whose new version is a multiple of
`EventSourcingOptions.SnapshotEvery` (100 by default, at least 1) SHALL be written as a full snapshot instead of a diff.
`Replay` stays the aggregate's own `LoadFromEvents`. Ignored and masked fields rebuild at their default.

#### Scenario: Rebuilding from the latest snapshot

- **Given** change mode with a snapshot every 3 versions, and an entity updated six times
- **When** it is rebuilt from the events from version 6 alone, and from all of them
- **Then** both give the state the store holds, and the payloads read full, diff, snapshot, diff, diff, snapshot, diff

### Requirement: A record is restored to an earlier version as a new change

The wrappers' `Restore` / `RestoreAsync(id, toVersion)` SHALL write the record's state at `toVersion` (rebuilt as above) as an
ordinary update inside a cause named `restore` whose parameters carry `version`, so the history gains one event and loses
none. Fields left out of events or masked SHALL keep their current value (inside a list: their default), and the
`RestoreResult.NotRestored` list SHALL name them. When the record already has that state nothing SHALL be written
(`Changed` false). A record that is not in the store SHALL be refused with `EntityNotFoundException`, and a version at which
it did not exist with `InvalidOperationException`.

#### Scenario: Restoring an older version
- **Given** a record at version 3 in full or diff mode
- **When** `RestoreAsync(id, 1)` runs
- **Then** the stored record has version 1's values except its ignored and masked fields, and version 4 is a `restore` event
  whose cause records version 1

#### Scenario: Restoring the current state
- **Given** a record at version 2
- **When** `RestoreAsync(id, 2)` runs
- **Then** `Changed` is false and no event is appended

### Requirement: A cause is undone newest first, and what changed since is a conflict

The wrappers' `UndoCause` / `UndoCauseAsync(cause)` SHALL undo the events the cause wrote to this store's records (TASK-1165,
TASK-1166, FEATURE-025 D13): per record, newest version first, each update's changes (the diff between the states rebuilt just
before and just after it) SHALL be put back, unless the record changed at or around the same place since (the same path, one
inside the other, or the same list item or value): such a change SHALL be left as it is and reported in `Conflicts` with the
value the cause wrote and the current one. A removed list item SHALL come back at the end of the list. Each changed record
SHALL get one update, written under a cause `undo {name}` whose parameters carry `undoes` (the undone cause's id), so an undo
can be undone. A record the cause deleted SHALL be recreated (a `Created` event at the next version) from its state just
before the delete, unless it exists again (a conflict whose `Reason` says so); a record the cause created SHALL be deleted
once its later changes are undone, unless it then differs from its created state (a conflict, and it stays). Ignored and
masked fields SHALL keep their current values (their default on a recreated record) and be listed in `NotRestorable`.
Records whose events name another entity type, or that were deleted since, SHALL be listed in `Skipped` and left alone; a
cause with no id SHALL be refused.

#### Scenario: An import that created, renamed and deleted

- **Given** a cause that created a record and renamed it, renamed a second, and deleted a third
- **When** the cause is undone
- **Then** the first is deleted, the second has its old name, and the third is back as it was before the delete; each has one
  new event under `undo RPO import`

#### Scenario: An import undone around a later edit

- **Given** a cause that changed a record's `Name` and `Score`, and a later edit of `Name` outside it
- **When** the cause is undone
- **Then** `Score` is back, `Name` keeps the edit and is reported as a conflict, and the record has one new `undo RPO import`
  event

#### Scenario: Undoing the undo

- **Given** an undone cause
- **When** the undo's own cause is undone
- **Then** the record has the values the first cause wrote again

### Requirement: A wrapped store's update events hold the whole entity or only what changed

`EventSourcingOptions.Updates` SHALL choose what an update event holds (TASK-1084, FEATURE-025 D1, D3, D10):
`UpdatePayload.Full`, the default, writes every event byte for byte as before (no metadata); `UpdatePayload.Diff` writes
the `EntityDiff` of the stored state and the new one, under the field policy, with `diff` / `updated` metadata. In diff
mode a single and a collection update SHALL read each stored entity first, and a filter-based update (`Action<T>` and
`PropertyUpdate<T>`) SHALL copy each row before changing it; an update whose stored entity is missing SHALL be refused with
`EntityNotFoundException` before any event is appended. An update whose diff is empty SHALL append no event and leave the
entity's version where it was, the store write still happening. Create events stay full and delete events unchanged; a
second writer of a version is still refused by the event store. The same holds on the sync and async wrappers.

#### Scenario: A re-import of unchanged data adds nothing

- **Given** a store wrapped in diff mode, holding an entity at version 1
- **When** the entity is updated with only an ignored field changed
- **Then** no event is appended, the event version stays 1, and the store holds the new value

### Requirement: A field can be left out of every event or recorded only as changed

A property marked `[EventIgnore]` (or listed in `EventSourcingOptions.Ignore` where the store is wrapped) SHALL never
appear in an event, and one marked `[EventMask]` (or listed in `Mask`) SHALL appear only as changed (TASK-1083, FEATURE-025
D9). Paths are dotted property names at any depth; inside a list they name the items' property. A listed path naming no
property, or a path both ignored and masked, SHALL be refused where the store is wrapped. A wrapper's full payload SHALL be
written from a copy with those fields at their default; `EntityDiffer.Compute(before, after, policy)` SHALL skip an
ignored field, record a changed masked field as a `Set` with `Masked` and no values, and redact the whole values it carries
(an object set whole, a list recorded whole, an added or removed item). Applying a masked change SHALL change nothing, so a
rebuild leaves an ignored or masked field at its default: the documented limit, also for undo.

#### Scenario: A password hash and a session never reach the history

- **Given** an account whose `PasswordHash` is masked and `Session` ignored (by attribute, or by the wrapping lists)
- **When** it is created through the wrapper, and later both fields change
- **Then** no event's data contains either value, and the diff lists `PasswordHash` as changed with no values and nothing
  for `Session`

### Requirement: An event's metadata has one shape, one writer and one reader

`EventMetadata.Write` SHALL store an event's metadata as one JSON shape (TASK-1082, FEATURE-025 D7, D11), fixed with
System.Text.Json and independent of the serializer used for event data: `payload` (`full` / `diff` / `snapshot`),
`operation` (`created` / `updated` / `deleted`), an optional `cause` (`id`, `startedAt`, `name`, `parameters`, `context`, text
values) and an optional `entity` (the entity type's full name, written with a cause, TASK-1166), camelCase, nulls left out. `EventMetadata.Read` SHALL read that shape, ignoring fields it does not know; an event whose
metadata is null, empty or blank SHALL read as a full entity whose operation is its event type (`Created` / `Updated` /
`Deleted`, else none), as every event written before FEATURE-025; any other metadata SHALL be refused with
`FormatException` naming the event, since what its data holds cannot be known. The shape SHALL survive every event store
(the shared event-store contract). The store wrappers write it for diff and snapshot updates and for every event inside a
cause (TASK-1084, TASK-1086).

#### Scenario: Old and new events read on one history

- **Given** an aggregate with a `Created` event stored without metadata and a later event stored with a diff payload, an
  `updated` operation and a cause
- **When** the history is read back from the store
- **Then** the first reads as full / created with no cause, the second as diff / updated with its cause's name, parameters
  and context

### Requirement: Event recording on single-entity writes

The system SHALL, in `EventSourcingStoreWrapper` / `AsyncEventSourcingStoreWrapper`, record one `DomainEvent` per
create, update and delete BEFORE writing to the inner store: apply the caller's store delegate, (on create) assign
the entity's Guid with `EnsureGuid()`, read the aggregate's current version from the event store
(`GetVersion` / `GetVersionAsync`, 0 for an unknown aggregate), build an event with version `current + 1`, event
type `"Created"` / `"Updated"` / `"Deleted"`, the entity's `Version` set to the new version **before** it is serialized
as `EventData` (TASK-713: the payload carried the previous version, measured), `UserGuid` from the wrapper's
`currentUser` delegate read at that write (null when none was given), and `OccurredAt` from the wrapper's clock, append
it, then forward the write to the inner store with no store delegate. An update or delete of a null entity or an entity with a null `Guid` SHALL return without recording or
writing anything. Reads, counts, `Init`, `Destroy` and `CreateInstance` SHALL be forwarded unchanged.

#### Scenario: Create records a Created event under the persisted Guid

- **Given** an `IEventSourced` entity with a null `Guid` and an event store holding no events for any aggregate
- **When** `AsyncEventSourcingStoreWrapper.CreateAsync(item)` is called
- **Then** the entity's Guid is assigned first, one event with that `AggregateGuid`, `Version = 1` and `EventType = "Created"` is appended, `item.Version` becomes 1, and the inner create receives the same entity — so the event and the row share one Guid (CR-C06)

#### Scenario: The event payload carries its own version (TASK-713)

- **Given** a stored aggregate at event version 3 and an entity whose `Version` is 3
- **When** it is updated through the event-sourcing wrapper
- **Then** the appended event has `Version = 4` and its `EventData` carries `Version = 4`; the entity reaches the inner store with `Version = 4`

#### Scenario: The event is appended even when the inner write then fails

- **Given** an inner store whose update throws
- **When** `UpdateAsync(data)` is called through the event-sourcing wrapper
- **Then** the "Updated" event has already been appended and stays in the event store, `data.Version` has been incremented, and the inner exception propagates — the append and the write are not atomic

#### Scenario: A concurrent append is refused before anything is written

- **Given** another writer appends an event for the same aggregate between this wrapper's version read and its append
- **When** the event store refuses the append with `EventStoreConcurrencyException`
- **Then** that exception (carrying `AggregateGuid` and the taken `Version`) propagates and the inner store is not written

#### Scenario: Update without a Guid is silently skipped

- **Given** an entity whose `Guid` is null
- **When** `EventSourcingStoreWrapper.Update(data)` or `Delete(data)` is called
- **Then** no event is appended, the inner store is not called, and no exception is thrown

#### Scenario: The user is read at each write (TASK-713)

- **Given** a chain `StoreWrapperBuilder` built with an `IAuditContext` and an event store
- **When** two writes are recorded while the context's `CurrentUserGuid` changes between them
- **Then** each event carries the user current at its write; without an audit context `UserGuid` is null. (It was a
  settable `CurrentUserGuid` on the shared wrapper, which the builder never set.)

### Requirement: Event recording on bulk and filter-based writes

The system SHALL, in `EventSourcingBulkStoreWrapper` / `AsyncEventSourcingBulkStoreWrapper`, materialize a
bulk write's items into a list, build one event per item, append them all with one `AppendRange` / `AppendRangeAsync`, and
then make one inner bulk write with the list. The filter-based `Action<T>` update and filter delete SHALL read
the matching rows from the inner store, apply the action (update), record one event per row, append them, and
then write the rows back with the inner entity-collection update or delete — never the inner filter overload.
The `PropertyUpdate<T>` update SHALL do nothing when it has no assignments, and otherwise take the `Action<T>`
path with `updates.ApplyTo(entity)`. A null bulk collection SHALL be a no-op. A bulk update holding a null item or one
without a `Guid` SHALL throw `EntityNotFoundException` before any event is appended (TASK-713: its siblings' events were
appended, then the inner store refused the call, measured); a bulk delete SHALL leave such items out of both the events
and the inner call. Every filter-based write SHALL refuse a null filter (`ArgumentNullException`) and one that reduces
to every row (`WholeTableWriteException`, through `BoundedFilterGuard`) before reading anything; `x => true`, the
explicit all-rows filter, is let through (TASK-713: both rewrote or deleted every row with an event each, measured).

#### Scenario: One append for a whole batch

- **Given** a batch of three new entities
- **When** `AsyncEventSourcingBulkStoreWrapper.CreateAsync(items)` is called
- **Then** each item gets a Guid and its own `"Created"` event at its own next version, the three events are appended in one `AppendRangeAsync`, and the inner collection create receives the three items with their `Version` set

#### Scenario: A filtered update becomes read, apply, write

- **Given** a filter matching two stored rows and a `PropertyUpdate<T>` setting a business field
- **When** `AsyncEventSourcingBulkStoreWrapper.UpdateAsync(filter, updates)` is called
- **Then** the two rows are read with that filter, the update is applied to each in memory, two `"Updated"` events are appended, and the rows are written with the inner collection update — the native filter update of the inner store is not used

#### Scenario: A soft delete in a built chain is recorded as an update

- **Given** a chain built for a `T` implementing `IEventSourced` and `ISoftDeletable` with an event store supplied
- **When** an entity is deleted through the chain
- **Then** the SoftDelete decorator turns it into an update, so the event-sourcing wrapper beneath records an `"Updated"` event carrying the non-null `DeletedAt`, not a `"Deleted"` event

#### Scenario: An empty PropertyUpdate writes nothing

- **Given** a `PropertyUpdate<T>` with no assignments
- **When** `UpdateAsync(filter, updates)` / `Update(filter, updates)` is called on the event-sourcing bulk wrapper
- **Then** nothing is read, appended or written (SH-M032)

### Requirement: Event-sourcing wrapper construction and access

The system SHALL require a non-null inner store and event store in the event-sourcing wrappers' constructors
(`ArgumentNullException`), default the serializer to `SystemJsonSerializer` and the clock to a new
`SystemDateTimeProvider`, and offer `WithEventSourcing` extensions that return the bulk wrapper when the given
store is a bulk store and the single-entity wrapper otherwise. The wrappers SHALL implement `IStoreWrapper<T>`
(`GetInnerStore()` and `GetInnerStoreAs<TInner>()`), expose the event store, rebuild an aggregate with
`Replay` / `ReplayAsync` (a new instance loaded from the aggregate's events through `LoadFromEvents`, which
applies each and then clears the uncommitted list) and return the history with `GetHistory` /
`GetHistoryAsync`. `AsyncEventSourcingBulkStoreWrapper` SHALL implement `IAsyncAggregatableStore<T>` and forward
`AggregateAsync` unchanged through `StoreChain.AggregateThrough`; the sync wrappers SHALL NOT aggregate. `Save` /
`SaveAsync` SHALL route through `StoreSave` with the wrapper's own create and update.

#### Scenario: Extension picks the bulk wrapper for a bulk store

- **Given** an `IAsyncStore<T>` reference whose object is also an `IAsyncBulkStore<T>`
- **When** `store.WithEventSourcing(eventStore)` is called
- **Then** an `AsyncEventSourcingBulkStoreWrapper<IAsyncBulkStore<T>, T>` is returned

#### Scenario: A built chain aggregates through the event-sourcing link

- **Given** a chain whose innermost decorator is `AsyncEventSourcingBulkStoreWrapper` over an aggregatable raw store
- **When** `AggregateAsync(query)` is called on the outermost decorator
- **Then** the event-sourcing link forwards the query unchanged and the raw store aggregates it

#### Scenario: Replay rebuilds from events

- **Given** an aggregate with three stored events
- **When** `ReplayAsync(aggregateId)` is called
- **Then** a new instance from `CreateInstance()` has each event applied in order, its `Version` equals the last event's version (for `EventSourcedAggregate`), and its uncommitted events are empty

### Requirement: Event store contract over Core seams

The system SHALL give every `IAsyncEventStore` built on `AbstractAsyncEventStore` one non-virtual public contract over
protected `*Core` seams (TASK-995): `AppendAsync` refuses a null event (`ArgumentNullException`) and appends a one-event
batch; `AppendRangeAsync` refuses a null collection or element (`ArgumentNullException` / `ArgumentException`),
does nothing for an empty batch, and otherwise hands the batch to `AppendRangeCoreAsync`; the reads map onto
`ReadCoreAsync` with an open bound where none is given.

#### Scenario: An empty batch writes nothing

- **Given** an event store derived from `AbstractAsyncEventStore`
- **When** `AppendRangeAsync(new IEvent[0])` is called
- **Then** it completes without calling `AppendRangeCoreAsync`

#### Scenario: A null event in a batch is refused before anything is written

- **Given** a batch of two events and a null
- **When** `AppendRangeAsync(batch)` is called
- **Then** an `ArgumentException` for `events` is thrown and `AppendRangeCoreAsync` is not called

#### Scenario: Version-bounded reads map onto one seam

- **Given** an event store derived from `AbstractAsyncEventStore`
- **When** `ReadAsync(id)`, `ReadUpToVersionAsync(id, 5)` and `ReadFromVersionAsync(id, 3)` are called
- **Then** `ReadCoreAsync` is called with bounds `(null, null)`, `(null, 5)` and `(3, null)` respectively

### Requirement: Default event store over any store

The system SHALL store each event, in the default `AsyncStoreEventStore` over any `IAsyncBulkStore<EventRecord>`, as an
`EventRecord` whose Guid is `EventRecord.IdFor(aggregate, version)` (a name-based v5 UUID, the same in every
process), creating a batch's records one at a time in order, so a second writer of a
version hits an existing id: the store's `StoreUniqueViolationException` SHALL surface as `EventStoreConcurrencyException`
for that event, after the records the batch already created are removed (TASK-995).

#### Scenario: Two writers of one version

- **Given** two `AsyncStoreEventStore` instances, in different processes, over one database-backed store
- **When** both append an event for aggregate `A` at version 1
- **Then** both records get the id `IdFor(A, 1)`, the backend refuses the second create, and the second writer gets `EventStoreConcurrencyException` with `AggregateGuid = A` and `Version = 1`

#### Scenario: A conflict part-way through a batch leaves nothing

- **Given** aggregate `A` already holds version 3
- **When** a batch of versions 2, 3 and 4 is appended
- **Then** version 2 is created, version 3 is refused, version 2's record is removed again, and `EventStoreConcurrencyException` for version 3 is thrown; version 4 is never written

#### Scenario: A version twice in one batch is a conflict

- **Given** a batch holding two events of aggregate `A` at version 1
- **When** it is appended to the default store
- **Then** the second create collides with the batch's own record, which is not cleared, so the first record is removed and `EventStoreConcurrencyException` for version 1 is thrown

#### Scenario: A failure that cannot be undone says what remains

- **Given** a batch whose second create fails and whose removal of the first record fails too
- **When** the batch is appended
- **Then** an `InvalidOperationException` naming the remaining `aggregate@version` records is thrown, its inner `AggregateException` carrying both the create failure and the removal failure

#### Scenario: The record id is stable across processes

- **Given** an aggregate Guid and a version
- **When** `EventRecord.IdFor` is computed in two processes
- **Then** both return the same RFC 9562 version 5 UUID, derived by SHA-1 from `"{aggregate:D}:{version}"` (invariant culture) under the fixed Birko namespace

### Requirement: Default event store reads

The system SHALL, in `AsyncStoreEventStore`, read an aggregate's events filtered by aggregate and the optional version
bounds, ordered by version; `ReadAllFromAsync(from)` as the records with `OccurredAt >= from`, ordered by `OccurredAt`,
then aggregate, then version; and `GetVersionAsync` as the highest visible version, 0 when there is none, scanning the
aggregate's top 16 records at a time. Every read SHALL leave out abort markers and the records of a batch that
is not whole (TASK-1000).

#### Scenario: A batch cut short by a crash is not read

- **Given** a writer stored versions 1 to 3 of a 5-event batch for aggregate `A` and then stopped
- **When** `ReadAsync(A)`, `ReadAllFromAsync(t)` or `GetVersionAsync(A)` is called
- **Then** none of the three records is returned and the version is that of the last visible event below them (0 when none)

#### Scenario: A whole batch read in one page costs no lookup

- **Given** a whole 3-event batch, all of whose records are among the records a read returned
- **When** the read filters for visibility
- **Then** the batch is shown without a further query; a batch only partly among them (as when `ReadUpToVersionAsync` cuts it) is looked up once by batch id and shown when whole

### Requirement: Batch marking and whole-batch verification

The system SHALL, in `AsyncStoreEventStore`, stamp each record with `WrittenAt` (UTC) and mark every record of a batch of
two or more with a new batch id, the batch size and the record id of its last event; a single event carries no mark and
stays one write. A failed marked batch SHALL remove its records by batch id, never by record id, and a marked batch
SHALL check after its last create that it is whole, failing with `EventStoreConcurrencyException` on its last event
otherwise (TASK-1000).

#### Scenario: A batch cleared under its writer is not reported as success

- **Given** a writer slower than `AbandonedBatchLease` between two events of its batch, whose batch another append clears as abandoned
- **When** its last create succeeds
- **Then** the completeness check finds the batch not whole, its remaining records are removed by batch id, and `EventStoreConcurrencyException` for the batch's last event is thrown, wrapping an `InvalidOperationException` saying the batch was cleared

#### Scenario: Removal by batch id spares another writer's version

- **Given** a writer's batch was cleared and another writer then took one of its versions
- **When** the first writer's batch fails and is compensated
- **Then** only records carrying the first writer's batch id are deleted, so the other writer's event stays

### Requirement: Abandoned batches cleared after a lease

The system SHALL, when an `AsyncStoreEventStore` create collides with a record of another batch that is not whole and
whose newest record is at least `AbandonedBatchLease` old (default 30 s; a negative value throws
`ArgumentOutOfRangeException`), store an abort marker under that batch's last-event id, delete the batch by batch id and
create once more. A collision with an unbatched event, a whole batch, a younger batch or the writer's own batch SHALL be
a conflict (TASK-1000).

#### Scenario: An append after the lease repairs the stream

- **Given** an incomplete batch of aggregate `A` (versions 1 to 3 of 5) whose newest record was written more than 30 s ago
- **When** another writer appends version 1 for `A`
- **Then** an abort marker is created under the id of the batch's version 5, the batch's records are deleted, and the new version 1 is created

#### Scenario: A batch inside the lease is a conflict

- **Given** an incomplete batch whose newest record was written 5 s ago
- **When** another writer appends one of its versions
- **Then** nothing is cleared and the append fails with `EventStoreConcurrencyException`

#### Scenario: The marker and the last event exclude each other

- **Given** an abandoned-looking batch whose writer creates its last event while another writer is clearing it
- **When** the marker's create is refused because the last event's id now exists
- **Then** the batch is judged again once; if it is whole the append is a conflict, and if it still is not, nothing is cleared and the append is a conflict while the original writer's completeness check fails

#### Scenario: A batch already marked aborted is removed

- **Given** a batch holding an abort marker whose records were not all deleted
- **When** an append collides with one of its records
- **Then** the batch's records are deleted by batch id and the create is retried

### Requirement: Event store chosen from the store factory

The system SHALL return, from `factory.GetEventStore(o => …)`, the one registered override matching the
factory, else `AsyncStoreEventStore` over `factory.GetAsyncStore<EventRecord>()`. It SHALL refuse a null factory
(`ArgumentNullException`), two matching overrides (`InvalidOperationException` naming them) and the default on the `Json`
and `Xml` backends (`NotSupportedException`). `EventStoreOverrides.Add` SHALL refuse a blank name, a null delegate and a
name already registered, ignoring case (TASK-995).

#### Scenario: A registered override wins

- **Given** a store factory for the SQL backend and `o => o.AddSql()`
- **When** `factory.GetEventStore(o => o.AddSql())` is called
- **Then** the SQL override's event store is returned, not `AsyncStoreEventStore`

#### Scenario: No override falls back to the default store

- **Given** an InMemory store factory and no overrides
- **When** `factory.GetEventStore()` is called
- **Then** an `AsyncStoreEventStore` over the factory's `IAsyncBulkStore<EventRecord>` is returned

#### Scenario: File backends are refused

- **Given** a store factory whose `Backend` is `Json` or `Xml` (any case) and no matching override
- **When** `factory.GetEventStore()` is called
- **Then** a `NotSupportedException` says the backend cannot refuse a second writer of one version across processes

#### Scenario: Overrides are per call

- **Given** two calls of `GetEventStore` with different override registrations
- **When** each is resolved
- **Then** each sees only its own registrations; nothing is kept process-wide

### Requirement: Telemetry instrumentation wrappers

The system SHALL provide `InstrumentedStoreWrapper`, `InstrumentedBulkStoreWrapper`,
`AsyncInstrumentedStoreWrapper` and `AsyncInstrumentedBulkStoreWrapper`, each forwarding every operation to the
inner store unchanged (arguments, store delegates and return value) while timing it: on success it records the
duration histogram and operation counter and sets the activity status to Ok; on any exception (cancellation
included) it additionally increments the error counter, sets the activity status to Error with the exception's
message, and rethrows the original exception. Each measurement SHALL be tagged with the store type (the inner
store's runtime type, read once at construction), the entity type (`T`), both as `StoreTypeNames.Readable` gives them
(`AsyncInMemoryStore<Order>`, `Order`: no namespace, generic arity or assembly), the operation name (`Init`, `Destroy`,
`Count`, `Read`, `Create`, `Update`, `Delete`, `Save`) and whether the call is a bulk one, and each activity SHALL
be named `"{entityType}.{operation}"` (TASK-1064). `CreateInstance` SHALL be forwarded uninstrumented, and the bulk wrappers'
`ReadFirst` / `ReadFirstAsync` SHALL call the inner store's own `ReadFirst` (CR-M252). The constructors SHALL
refuse a null inner store with `ArgumentNullException`. The wrappers SHALL implement `IStoreWrapper<T>`, and
the bulk ones `IAggregatableStore<T>` / `IAsyncAggregatableStore<T>`, forwarding through the chain (TASK-724). `StoreWrapperBuilder` SHALL NOT add them; the
`WithInstrumentation` / `WithBulkInstrumentation` / `WithAsyncInstrumentation` / `WithAsyncBulkInstrumentation`
extensions construct them.

#### Scenario: A failed operation is counted as an error and rethrown

- **Given** an `AsyncInstrumentedBulkStoreWrapper` whose inner `DeleteAsync(filter)` throws
- **When** `DeleteAsync(filter)` is called
- **Then** the duration and count are recorded with `operation = Delete` and the bulk tag true, the error counter is incremented, the activity status is Error, and the same exception reaches the caller

#### Scenario: Store type tag names the concrete store, readably (TASK-1064)

- **Given** an `AsyncInMemoryStore<Order>` wrapped as `AsyncInstrumentedBulkStoreWrapper<IAsyncBulkStore<Order>, Order>`
- **When** `ReadAsync` is recorded
- **Then** the activity is named `Order.Read`, and the span and every measurement carry store type
  `AsyncInMemoryStore<Order>` and entity type `Order`, not the type argument's assembly-qualified full name

#### Scenario: Instrumentation forwards aggregation (TASK-724)

- **Given** an instrumented bulk wrapper (sync or async) around an aggregatable chain
- **When** a caller aggregates through it, directly or through a Patterns decorator above it
- **Then** the inner store answers, and the call is recorded as operation `Aggregate` (the cast failed and the decorator
  above threw `NotSupportedException`, measured)

### Requirement: Clock abstraction

The system SHALL supply the current instant to the decorators through `IDateTimeProvider`, exposing
`UtcNow`, `OffsetUtcNow` and `Today`, with `SystemDateTimeProvider` reading the machine clock and
`TestDateTimeProvider` holding a settable instant that defaults to `2026-01-01T12:00:00+00:00`.

#### Scenario: System provider derives Today from UtcNow

- **Given** a `SystemDateTimeProvider`
- **When** `Today` is read
- **Then** it is `DateOnly.FromDateTime(DateTime.UtcNow)` — the UTC date, not the local one

#### Scenario: Test provider freezes time

- **Given** a `TestDateTimeProvider` with no initial time
- **When** `UtcNow` is read twice with no intervening call
- **Then** both reads return the identical instant `2026-01-01T12:00:00Z`

#### Scenario: Test provider is advanced and set

- **Given** a `TestDateTimeProvider`
- **When** `Advance(TimeSpan.FromDays(1))` then `SetTime(new DateTimeOffset(2027, 3, 4, 5, 6, 7, TimeSpan.Zero))` are called
- **Then** `UtcNow` first reports `2026-01-02T12:00:00Z` and then `2027-03-04T05:06:07Z`, and `Today` tracks the same date

### Requirement: Concurrency exception surface

The system SHALL expose `ConcurrentUpdateException` with nullable `EntityType`, `EntityGuid` and
`ExpectedVersion` properties that are populated only by the `(Type, Guid, long)` constructor, and SHALL
default the parameterless constructor's message to `"The entity has been modified by another process."`.

#### Scenario: Diagnostic constructor populates the properties

- **Given** `new ConcurrentUpdateException(typeof(Order), id, 3)`
- **When** the exception is inspected
- **Then** `EntityType`, `EntityGuid` and `ExpectedVersion` are `typeof(Order)`, `id` and `3`

#### Scenario: Message-only constructor leaves the properties null

- **Given** `new ConcurrentUpdateException("custom message")` or `new ConcurrentUpdateException()`
- **When** the exception is inspected
- **Then** `EntityType`, `EntityGuid` and `ExpectedVersion` are all null
