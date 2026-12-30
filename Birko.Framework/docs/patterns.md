# Data Patterns Guide

## Overview

Birko.Data.Patterns provides cross-cutting data access patterns implemented as decorator wrappers around existing stores and repositories: Unit of Work, Soft Delete, Audit, Default Constraint, Sluggable, Paging, Specifications, and Optimistic Concurrency.

## Unit of Work

Batches multiple store operations into a single atomic transaction.

### Interface

```csharp
public interface IUnitOfWork : IAsyncDisposable
{
    Task BeginAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

public interface IUnitOfWork<TContext> : IUnitOfWork
{
    TContext Context { get; }
}
```

### Exceptions

- `NoActiveTransactionException` — commit/rollback called without begin
- `TransactionAlreadyActiveException` — begin called while already active
- `UnitOfWorkException` — general UoW failures

Platform-specific implementations live in provider projects (e.g., `Birko.Data.SQL/UnitOfWork/`).

## Soft Delete

Marks entities as deleted instead of physically removing them.

### Model Interface

```csharp
public interface ISoftDeletable
{
    DateTime? DeletedAt { get; set; }
}
```

### Store Wrappers

```csharp
// Wrap any store to auto-filter deleted records and soft-delete on Delete()
var store = new AsyncDataBaseBulkStore<PostgreSQLConnector, Product>();
var softStore = new AsyncSoftDeleteStoreWrapper<Product>(store);

// Delete sets DeletedAt instead of removing:
await softStore.DeleteAsync(product);  // product.DeletedAt = DateTime.UtcNow

// All reads automatically filter out soft-deleted records:
var active = await softStore.ReadAsync();  // Only non-deleted items

// Filter-based bulk operations respect soft-delete:
await softStore.UpdateAsync(x => x.Price > 100,
    new PropertyUpdate<Product>().Set(x => x.Active, false));  // Only updates non-deleted
await softStore.DeleteAsync(x => x.IsExpired);                  // Soft-deletes matching non-deleted
```

A soft-deleted row is invisible to updates as it is to reads: `Update` of one throws `EntityNotFoundException` (a bulk
update writes its live items, then reports the deleted Guids), so a stale copy cannot resurrect it. Deleting a row that
is already deleted keeps its original `DeletedAt`. A soft delete also retires a default: `IsDefault` becomes `false` and
an `IDefaultMarker`'s marker `null`, on every delete path (TASK-638). The row is invisible, so it cannot be the default,
and a marker it kept would hold the unique index against every later promotion. `Save` of a soft-deleted entity throws
`EntitySoftDeletedException`; bring it back with `Restore(entity)` / `RestoreAsync(entity)` on the soft-delete wrapper,
which clears `DeletedAt` and writes it (TASK-649). A filtered `Update` / `Delete` checks **your** filter before adding
the not-deleted clause: a null filter throws `ArgumentNullException`, and one that reduces to every row throws
`WholeTableWriteException` (TASK-159).

### Expression Helper

```csharp
// Combine custom filter with not-deleted filter:
var filter = SoftDeleteFilter.CombineWithNotDeleted<Product>(p => p.Price > 100);
```

## Audit

Automatically tracks who created and modified entities.

### Model Interface

```csharp
public interface IAuditable
{
    Guid? CreatedBy { get; set; }
    Guid? UpdatedBy { get; set; }
}
```

### Audit Context

```csharp
public interface IAuditContext
{
    Guid? CurrentUserGuid { get; }
}
```

### Store Wrappers

```csharp
var auditContext = new MyAuditContext(currentUserId);
var store = new AsyncDataBaseBulkStore<MSSqlConnector, Order>();
var auditedStore = new AsyncAuditStoreWrapper<Order>(store, auditContext);

// Create auto-sets CreatedBy:
await auditedStore.CreateAsync(order);  // order.CreatedBy = currentUserId

// Update auto-sets UpdatedBy:
await auditedStore.UpdateAsync(order);  // order.UpdatedBy = currentUserId
```

## Timestamp

Automatically manages `CreatedAt`, `UpdatedAt`, and `PrevUpdatedAt` timestamps on store operations.

### Model Interface

```csharp
// In Birko.Data.Core (Birko.Data.Models namespace)
public interface ITimestamped
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
    DateTime? PrevUpdatedAt { get; set; }
}
```

`AbstractLogModel` implements `ITimestamped`, so all existing log models work automatically.

### Store Wrappers

```csharp
var clock = new SystemDateTimeProvider(); // or any IDateTimeProvider
var store = new AsyncDataBaseBulkStore<PostgreSQLConnector, Order>();
var timestampedStore = new AsyncTimestampBulkStoreWrapper<Order>(store, clock);

// Create sets CreatedAt + UpdatedAt to UtcNow, PrevUpdatedAt to null:
await timestampedStore.CreateAsync(order);

// Update shifts UpdatedAt into PrevUpdatedAt, sets new UpdatedAt:
await timestampedStore.UpdateAsync(order);
```

### Stacking with Other Decorators

```csharp
// Stack: versioning -> default -> soft delete -> sluggable -> audit -> timestamp -> base store
var store = new AsyncVersionedStoreWrapper<Order>(
    new AsyncDefaultStoreWrapper<IAsyncBulkStore<Order>, Order>(
        new AsyncAuditStoreWrapper<Order>(
            new AsyncTimestampStoreWrapper<Order>(
                new AsyncSoftDeleteStoreWrapper<Order>(baseStore, clock),
                clock),
            auditContext)));
```

### Writes that are not edits (TASK-677)

A hit counter, a last-seen time or a job's progress should not overwrite "who last edited this, and when". Three ways
to say so; the Audit and Timestamp decorators honour all three, async and sync, and tenant scoping and soft delete
still apply (do not bypass the chain for this):

```csharp
// 1. A column whose writes are never edits: a filtered update touching only such columns is not stamped.
public class Redirect : AbstractModel, IAuditable, ITimestamped
{
    [NotAuditedField] public int HitCount { get; set; }
    // ...
}
await store.UpdateAsync(x => x.Slug == slug, new PropertyUpdate<Redirect>().Increment(x => x.HitCount, 1));

// 2. One update that is not an edit:
await store.UpdateAsync(x => x.Guid == id, new PropertyUpdate<Job>().Set(x => x.Progress, 40).NotAnEdit());

// 3. A scope: no update inside it is stamped (entity, Action<T> and PropertyUpdate updates); creates still are.
using (AuditSuppression.Begin())
{
    await store.UpdateAsync(job);
}
```

An update that also sets an ordinary column is stamped. The scope reaches every update inside it, an edit included,
so keep it around the non-edit write; prefer the attribute or the flag.

### Imports and system jobs

Two more scopes keep values the caller set, for the cases where the decorators' own stamp would be wrong:

```csharp
// An import keeps the source system's CreatedAt / UpdatedAt on create (a time left at its default is still stamped).
using (TimestampImportScope.Begin())
{
    await store.CreateAsync(importedInvoices);
}

// A background job stamps its own principal; a CreatedBy / UpdatedBy left null is stamped with the current user.
using (AuditPrincipalScope.Begin())
{
    await store.CreateAsync(new Report { CreatedBy = SystemUsers.Scheduler, UpdatedBy = SystemUsers.Scheduler });
}
```

Outside these scopes the decorators always stamp: the clock on create, and the current user even when nobody is
authenticated, so an anonymous write cannot choose its own `CreatedBy`. On update, `PrevUpdatedAt` is the **stored**
`UpdatedAt`, read before the write, not the value on the object you pass in.

## Default Constraint

Enforces that only one entity in a store can have `IsDefault = true` at a time.

### Interface

Uses `IDefault` from `Birko.Contracts`:

```csharp
public interface IDefault
{
    bool IsDefault { get; set; }
}
```

### Usage

```csharp
// Wrap a bulk store to enforce single-default constraint
var store = new AsyncDefaultStoreWrapper<IAsyncBulkStore<Currency>, Currency>(baseStore);

// Creating with IsDefault=true automatically unsets all other defaults:
await store.CreateAsync(newCurrency);

// Updating with IsDefault=true does the same:
await store.UpdateAsync(existingCurrency);
```

> **Note:** Requires a bulk store (`IBulkStore<T>` / `IAsyncBulkStore<T>`) because enforcing the constraint needs bulk read and update to find and unset other defaults.

A filtered update enforces it too: `Update(filter, action)` and a `PropertyUpdate` that sets `IsDefault` read the
matches, keep the last one marked default, unset every other, and write once. A `PropertyUpdate` that does not touch
`IsDefault` stays a native filtered update (TASK-159).

### Concurrent writers (TASK-632)

The decorator reads, then writes, so on its own two callers promoting different rows at the same moment can both store a
default. The storage closes that race when the model opts in with `IDefaultMarker`: a `bool? DefaultMarker` that the
decorator keeps `true` on the default row and `null` on every other (never `false`), under a unique index:

```csharp
public class Currency : AbstractModel, IDefaultMarker
{
    public bool IsDefault { get; set; }

    // SQL Server treats NULLs as equal for uniqueness, hence WhereNotNull; MySQL drops that term (rule 58).
    // A tenant-scoped model puts its tenant column first, in a [CompositeIndex].
    [IndexedField("UX_Currency_Default", IsUnique: true, WhereNotNull = new[] { nameof(DefaultMarker) })]
    public bool? DefaultMarker { get; set; }
}
```

The store refuses the second default with `StoreUniqueViolationException` (a `StoreException`). The decorator then unsets
the winner and writes again, so the last writer wins, up to 5 attempts. Within one batch, demotions are written before the
promotion they make room for. Measured on SQLite, PostgreSQL, MySQL and SQL Server.

Inside a caller's transaction (`SqlUnitOfWork`) the retry depends on the provider (TASK-685, measured live):

| Provider | After a refusal inside the transaction |
|---|---|
| SQL Server | the re-check sees the other writer's row and retries in place |
| PostgreSQL | retries in place: the write runs in a savepoint, so the refusal is rolled back to it instead of aborting the transaction (TASK-694) |
| MySQL | the re-check reads the snapshot from before the other commit, so the `StoreUniqueViolationException` stands |

A refusal that stands leaves the transaction usable on every provider, so you can carry on or roll back. Only the
writes these decorators retry take a savepoint: one costs two round trips, which doubled the cost of a write inside a
transaction on PostgreSQL. A write of your own that you mean to retry can do the same through
`RetryableWrite.RunAsync(store, () => store.CreateAsync(entity))`. Outside a transaction the four SQL providers retry. A failed re-check, in or out of a transaction, now surfaces as that typed refusal. The sync
decorators used to swallow it and rethrow the bare refusal. A connection fault during the re-check therefore reads as a
unique refusal too; the fault's message is kept in its text.

> ⚠ Without `IDefaultMarker` and its index, or on a store that enforces no unique index (ElasticSearch, RavenDB,
> Cosmos DB, JSON, XML, InMemory), the read-then-write only narrows the window. On MongoDB declare the index through the
> index manager as a partial one (TASK-636); a *sparse* one would refuse the second non-default, because Birko stores
> the null (measured, E11000):
>
> ```csharp
> await new MongoDBIndexManager(client).CreateAsync(new IndexDefinition
> {
>     Name = "UX_Currency_Default",
>     Fields = new[] { IndexField.Ascending(nameof(Currency.DefaultMarker)) },
>     Unique = true,
>     WhereNotNull = new[] { nameof(Currency.DefaultMarker) },
> }, "Currencies");
> ```
>
> `WhereNotNull` / `WhereNull` are the same two polarities SQL declares. MongoDB renders them as a `$type` filter and as
> `{ f: null }`; RavenDB, Cosmos DB and ElasticSearch have no partial index and refuse them.

### Variants

- `DefaultStoreWrapper<TStore, T>` — Sync, implements `IBulkStore<T>`
- `AsyncDefaultStoreWrapper<TStore, T>` — Async, implements `IAsyncBulkStore<T>`

## Sluggable

Auto-generates URL-friendly slugs from entity content and ensures uniqueness.

> **Concurrent writers (TASK-632).** The probe reads before the write, so two callers can both find a slug free. Declare
> a unique index on the slug column (`[IndexedField("UX_..._Slug", IsUnique: true)]`, in a `[CompositeIndex]` with the
> tenant column first where the model is tenant-scoped). The store then refuses the loser with
> `StoreUniqueViolationException`, and the wrapper probes again and takes the next suffix (up to 5 attempts). A refusal
> for another key surfaces at once. A batch create is retried only while none of it is stored. Stores that enforce no
> unique index leave the race narrowed, not closed.

### Interface

```csharp
public interface ISluggable
{
    string? Slug { get; set; }
    string? GetSlugSource();
}
```

### SlugGenerator

Static utility for slug processing:
- `Normalize(string)` — converts to lowercase, removes diacritics, replaces whitespace/delimiters with hyphens, strips non-alphanumeric characters
- `EnsureUnique` / `EnsureUniqueAsync` — appends numeric suffixes (-2, -3, etc.) when a duplicate slug exists in the store

### Usage

```csharp
public class Product : AbstractModel, ISluggable
{
    public string Name { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public string? GetSlugSource() => Name;
}

// Wrap a store to auto-generate slugs
var store = new AsyncSluggableBulkStoreWrapper<Product>(baseStore);

// Slug is auto-generated from GetSlugSource() on create:
var product = new Product { Name = "My Product" };
await store.CreateAsync(product); // product.Slug == "my-product"

// Duplicate names get numeric suffixes:
var product2 = new Product { Name = "My Product" };
await store.CreateAsync(product2); // product2.Slug == "my-product-2"
```

> **Soft delete (TASK-638).** A soft-deleted row keeps its slug until it is removed for good, so a new "My Product" after
> a soft delete gets `my-product-2`, and an old URL never starts pointing at a different item. The wrapper sits outside
> SoftDelete in the chain, so its reads hide deleted rows, but its slug probe asks the store beneath a SoftDelete wrapper
> (`ISoftDeleteStoreWrapper`) directly inside it. The unique index needs no `WhereNull = DeletedAt` scope; a scope would
> only let the store accept a duplicate the probe never offers.

### Variants

- `SluggableStoreWrapper<T>` — Sync, implements `IStore<T>`
- `SluggableBulkStoreWrapper<T>` — Sync bulk with batch collision tracking
- `AsyncSluggableStoreWrapper<T>` — Async, implements `IAsyncStore<T>`
- `AsyncSluggableBulkStoreWrapper<T>` — Async bulk with batch collision tracking

## Paging

Paginated queries with total count for UI pagination.

### PagedResult

```csharp
public class PagedResult<T>
{
    public IEnumerable<T> Items { get; }
    public long TotalCount { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalPages { get; }     // Computed
    public bool HasNextPage { get; }   // Computed
    public bool HasPreviousPage { get; } // Computed
}
```

### Repository Interfaces

```csharp
public interface IPagedRepository<T> where T : AbstractModel
{
    PagedResult<T> ReadPaged(int page, int pageSize,
                              Expression<Func<T, bool>>? filter = null,
                              OrderBy<T>? orderBy = null);
}

public interface IAsyncPagedRepository<T> where T : AbstractModel
{
    Task<PagedResult<T>> ReadPagedAsync(int page, int pageSize,
                                         Expression<Func<T, bool>>? filter = null,
                                         OrderBy<T>? orderBy = null,
                                         CancellationToken ct = default);
}
```

### Wrappers

```csharp
var repo = new AsyncDataBaseRepository<Product, PostgreSQLConnector>();
var pagedRepo = new AsyncPagedRepositoryWrapper<Product>(repo);

var result = await pagedRepo.ReadPagedAsync(
    page: 1,
    pageSize: 20,
    filter: p => p.Category == "Electronics",
    orderBy: new OrderBy<Product>(p => p.Name));

// result.Items, result.TotalCount, result.TotalPages, etc.
```

Async paging reads the page and then counts, one after the other: the wrapped repository may not serve two calls at
once.

A page and page size below 1 become 1, and a page size above the wrapper's cap becomes the cap: 1000 by default, or the
`maxPageSize` you pass (`new AsyncPagedRepositoryWrapper<Product>(repo, maxPageSize: 5000)`). So a page size taken from a
query string cannot read a whole table in one page. The result reports the page size actually used.

## Specifications

Composable, reusable query predicates.

### Interface

```csharp
public interface ISpecification<T>
{
    bool IsSatisfiedBy(T entity);
    Expression<Func<T, bool>> ToExpression();
}
```

### Usage

```csharp
public class ActiveProductSpec : Specification<Product>
{
    public override Expression<Func<Product, bool>> ToExpression()
        => p => p.IsActive && p.DeletedAt == null;
}

public class PriceRangeSpec : Specification<Product>
{
    private readonly decimal _min, _max;
    public PriceRangeSpec(decimal min, decimal max) { _min = min; _max = max; }

    public override Expression<Func<Product, bool>> ToExpression()
        => p => p.Price >= _min && p.Price <= _max;
}

// Compose with operators:
var spec = new ActiveProductSpec() & new PriceRangeSpec(10, 100);
// Or:
var spec = new ActiveProductSpec() | new PriceRangeSpec(0, 5);
// Negate:
var spec = !new ActiveProductSpec();

// Use with stores:
var products = await store.ReadAsync(spec.ToExpression());
```

## Optimistic Concurrency

Prevents lost updates in concurrent scenarios.

### Model Interface

```csharp
public interface IVersioned
{
    long Version { get; set; }
}
```

### Store Wrappers

```csharp
var store = new AsyncDataBaseBulkStore<PostgreSQLConnector, Order>();
var versionedStore = new AsyncVersionedStoreWrapper<Order>(store);

// Create assigns Version = 1
await versionedStore.CreateAsync(order);

// Update increments version and checks for conflicts
try
{
    await versionedStore.UpdateAsync(order);  // Checks stored version matches
}
catch (ConcurrentUpdateException ex)
{
    // ex.EntityType, ex.EntityGuid, ex.ExpectedVersion
    // Reload and retry
}
```

`Update` of a row that is not stored throws `EntityNotFoundException`, as every store's update does, so `SaveAsync` of an
unstored Guid creates it at Version 1. A write that fails for another reason (a timeout, a dropped connection) leaves
`order.Version` as it was, so retrying it is a retry, not a conflict (TASK-159). `StoreWrapperBuilder` has no versioned
link and refuses an `IVersioned` model; wrap the store yourself.

## Stacking Decorators

All patterns use the decorator pattern and can be composed:

```csharp
var baseStore = new AsyncDataBaseBulkStore<PostgreSQLConnector, Order>();

// Stack: versioning -> default -> soft delete -> sluggable -> audit -> timestamp -> base store
var store = new AsyncVersionedStoreWrapper<Order>(
    new AsyncDefaultStoreWrapper<IAsyncBulkStore<Order>, Order>(
        new AsyncAuditStoreWrapper<Order>(
            new AsyncTimestampStoreWrapper<Order>(
                new AsyncSoftDeleteStoreWrapper<Order>(baseStore, clock),
                clock),
            auditContext)));
```

## Store Decorator Composition (Birko.Data.Composition)

`StoreWrapperBuilder.Build<T>()` inspects entity type `T` at runtime and conditionally wraps an `IAsyncBulkStore<T>` with applicable decorators:

```csharp
// Automatically applies Tenant, Default, SoftDelete, Sluggable, Audit, Timestamp
// based on which interfaces T implements
var store = StoreWrapperBuilder.Build<Order>(rawStore, tenantContext, auditContext, clock);
```

**Decorator chain order (outermost to innermost):**
1. **Tenant** — applied if `T : ITenant`
2. **Default** — applied if `T : IDefault`
3. **SoftDelete** — applied if `T : ISoftDeletable`
4. **Sluggable** — applied if `T : ISluggable`
5. **Audit** — applied if `T : IAuditable`
6. **Timestamp** — applied if `T : ITimestamped`

## See Also

- [Tagging Guide](tagging.md)
- [Birko.Data.Patterns](https://github.com/Birko-Framework/Birko.Framework/tree/main/Birko.Data.Patterns)
