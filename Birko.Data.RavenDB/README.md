# Birko.Data.RavenDB

RavenDB document-based storage implementation for the Birko Framework with ACID transactions and built-in caching.

## Features

- Document-based CRUD with ACID transactions
- `RavenDbUnitOfWork`: a cluster-wide session; async stores on its database in the same flow join it (TASK-700), and
  updates inside it work on documents a cluster transaction wrote (TASK-702)
- Built-in caching and optimistic concurrency
- Full-text search via LINQ
- Include/Load pattern for reducing round trips
- Document patching without loading

## Installation

```bash
dotnet add package Birko.Data.RavenDB
```

## Dependencies

- Birko.Data.Core (AbstractModel)
- Birko.Data.Stores (store interfaces, Settings)
- RavenDB.Client

## Usage

```csharp
using Birko.Data.RavenDB.Stores;

var settings = new Birko.Data.RavenDB.Stores.Settings
{
    Location = "http://localhost:8080",
    Name = "MyApp"
};

var store = new RavenDBStore<Customer>();
store.SetSettings(settings);
await store.InitAsync();
var id = store.Create(customer);

// Query with LINQ
using (var session = Store.OpenSession())
{
    var customers = session.Query<Customer>()
        .Where(c => c.Email == email)
        .ToList();
}
```

## Collection names

RavenDB names a type's collection by its own convention (the pluralized class name), and does **not** read the BCL
`[Table]` attribute, unlike MongoDB, Cosmos DB and Elasticsearch since TASK-1024. A known difference, kept on purpose:
the collection name is part of every document id, so renaming it would orphan every existing document.

## API Reference

### Stores

- **RavenDBStore\<T\>** - Sync store
- **RavenDBBulkStore\<T\>** - Bulk operations
- **AsyncRavenDBStore\<T\>** - Async store
- **AsyncRavenDBBulkStore\<T\>** - Async bulk store

### Repositories

- **RavenDBRepository\<T\>** / **RavenDBBulkRepository\<T\>**
- **AsyncRavenDBRepository\<T\>** / **AsyncRavenDBBulkRepository\<T\>**

### Index Management

```csharp
using Birko.Data.RavenDB.IndexManagement;
using Birko.Data.Patterns.IndexManagement;

var indexManager = new RavenDBIndexManager(documentStore);

// Create index via uniform IIndexManager interface
await indexManager.CreateAsync(new IndexDefinition
{
    Name = "Orders/ByCustomer",
    Fields = new[] { IndexField.Ascending("CustomerId") },
    Properties = new Dictionary<string, object>
    {
        ["Map"] = "from o in docs.Orders select new { o.CustomerId, o.Total }"
    }
});

// List all indexes, check stale
var indexes = await indexManager.ListAsync();
var stale = await indexManager.GetStaleIndexesAsync();

// RavenDB-specific: reset, enable/disable, priority
await indexManager.ResetAsync("Orders/ByCustomer");
await indexManager.DisableAsync("Orders/ByCustomer");
await indexManager.EnableAsync("Orders/ByCustomer");
await indexManager.SetPriorityAsync("Orders/ByCustomer", IndexPriority.High);

// Deploy from AbstractIndexCreationTask
await indexManager.CreateFromTaskAsync<Orders_ByCustomer>();
```

## Related Projects

- [Birko.Data.Core](../Birko.Data.Core/) - Models and core types
- [Birko.Data.Stores](../Birko.Data.Stores/) - Store interfaces
- [Birko.Data.RavenDB.ViewModel](../Birko.Data.RavenDB.ViewModel/) - ViewModel repositories

## Reading your own writes

Every write the stores make (and a `RavenDbUnitOfWork` commit) waits for the indexes to include it before returning
(`RavenIndexWait`, TASK-828), so a query that follows a write sees it, as on every other provider. RavenDB answers a
query from an index that may lag the documents; without the wait, a query on a value just written missed a document
under load (measured). The cost is on the write: after the save, one request for the index statistics, plus one waiting
query per stale index over the collection. The wait is a separate request after the save (TASK-999). It gives up after
15 seconds and **never throws**: the write is already applied, and reporting it as failed would invite a retry that
repeats it.

## Server-side PropertyUpdate

`Update(filter, PropertyUpdate)` and `UpdateAll(PropertyUpdate)` patch each matching document on the server, all in one
`SaveChanges` (one transaction), when every assignment is exact in RavenDB's patch JavaScript (TASK-827). Every number
there is a double (measured: a stored `98765432109876543.21m` reads `98765432109876544`). So:

- **Patched on the server:** a `Set` of a string, bool, Guid, date, enum or integer (`long` within 2^53), and an
  `Increment` of `short`, `int` or `long`. The increment is range-checked on the server: one that overflows, or a `long`
  past 2^53, throws `OverflowException`, and no document is written.
- **Read-modify-save in C#, exact but not atomic:** a `decimal`, `double` or `float` value, a computed set (`Compute`),
  and any update made while a unit of work or a given session is active (a server patch could not join it).

## Filter-Based Bulk Operations

Supports filter-based update and delete via default read-modify-save pattern inherited from AbstractBulkStore. Native RavenDB `PatchByQueryOperation` support may be added in a future release.

## Choosing it by configuration (TASK-990)

`p.AddRavenDB()` registers this backend with `StoreFactory.Create` under the name `RavenDB`, so code that takes an
`IStoreFactory` runs on it without naming it. It takes `Url=…;Database=…`. The factory keeps one store per type. See
[Birko.Data.Stores — Choosing the backend by configuration](../Birko.Data.Stores/README.md).

## License

Part of the Birko Framework.
