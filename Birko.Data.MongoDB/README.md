# Birko.Data.MongoDB

MongoDB document-based storage implementation for the Birko Framework.

## Features

- Document-based CRUD operations (sync/async)
- Bulk operations with InsertMany/BulkWrite
- Flexible schema with embedded documents
- Multi-document transactions (MongoDB 4.0+)
- Change Streams for real-time data change notifications
- Aggregation Pipeline Builder for complex data transformations
- Index management

## Installation

```bash
dotnet add package Birko.Data.MongoDB
```

## Dependencies

- Birko.Data.Core (AbstractModel)
- Birko.Data.Stores (store interfaces, Settings)
- MongoDB.Driver

## Usage

```csharp
using Birko.Data.MongoDB.Stores;

var settings = new MongoDBSettings
{
    ConnectionString = "mongodb://localhost:27017",
    DatabaseName = "myapp",
    CollectionName = "customers"
};

var store = new MongoDBStore<Customer>(settings);
var id = store.Create(customer);

// Query
var filter = Builders<Customer>.Filter.Eq(x => x.Email, "john@example.com");
var results = collection.Find(filter).ToList();
```

## Collection names

⚠ **Breaking (TASK-1024, 2026-12-01).** A type's collection is named by its BCL `[Table("name")]`
(`System.ComponentModel.DataAnnotations.Schema`) when it carries one, as on SQL, and by its class name otherwise; an
explicit `collectionName` passed to `MongoDBClient` still wins. Before, it was always the class name, so data a type with
`[Table]` wrote earlier sits in the class-named collection and reads as empty now: rename the collection
(`db.<ClassName>.renameCollection("<name>")`) or configure the old name explicitly. The stores, `Destroy`, the view
translator and the localization index helper all use the one resolver, `Birko.Data.Models.StorageName.Of(type)`.
A `[Table]` that names a schema gives `schema.name`. Only the BCL attribute is read: Birko.Data.SQL's own `Table` attribute and fluent table registrations are not, so a model named only through them keeps its class name here.

## API Reference

### Stores

- **MongoDBStore\<T\>** - Sync store
- **MongoDBBulkStore\<T\>** - Bulk operations
- **AsyncMongoDBStore\<T\>** - Async store
- **AsyncMongoDBBulkStore\<T\>** - Async bulk store

### Repositories

- **MongoDBRepository\<T\>** / **MongoDBBulkRepository\<T\>**
- **AsyncMongoDBRepository\<T\>** / **AsyncMongoDBBulkRepository\<T\>**

### Change Streams

Monitor real-time data changes on collections:

```csharp
using Birko.Data.MongoDB.Stores;

// Watch for changes on a collection
var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<Customer>>()
    .Match(change => change.OperationType == ChangeStreamOperationType.Insert
                  || change.OperationType == ChangeStreamOperationType.Update);

using var cursor = await collection.WatchAsync(pipeline);

await foreach (var change in cursor.ToAsyncEnumerable())
{
    Console.WriteLine($"Operation: {change.OperationType}, Key: {change.DocumentKey}");
    var updatedDoc = change.FullDocument;
    // Process the change...
}
```

### Aggregation Pipeline Builder

Build complex data transformation and analysis queries:

```csharp
using MongoDB.Driver;

var pipeline = collection.Aggregate()
    .Match(c => c.IsActive)
    .Group(c => c.Region, g => new
    {
        Region = g.Key,
        TotalOrders = g.Sum(c => c.OrderCount),
        AverageSpend = g.Average(c => c.TotalSpend)
    })
    .SortByDescending(r => r.TotalOrders)
    .Limit(10);

var results = await pipeline.ToListAsync();
```

### Index Management

```csharp
using Birko.Data.MongoDB.IndexManagement;
using Birko.Data.Patterns.IndexManagement;

var indexManager = new MongoDBIndexManager(mongoClient);

// Create index via uniform IIndexManager interface
await indexManager.CreateAsync(new IndexDefinition
{
    Name = "idx_email",
    Fields = new[] { IndexField.Ascending("Email") },
    Unique = true
}, scope: "Users");

// List all indexes on a collection
var indexes = await indexManager.ListAsync(scope: "Users");

// MongoDB-specific helpers
await indexManager.CreateTtlIndexAsync("Sessions", "ExpiresAt", TimeSpan.FromHours(24));
await indexManager.CreateTextIndexAsync("Products", "idx_search", new[] { "Name", "Description" });
await indexManager.CreateCompoundIndexAsync("Orders", "idx_user_date",
    new[] { IndexField.Ascending("UserId"), IndexField.Descending("CreatedAt") });
await indexManager.DropAllAsync("TempCollection");
```

## Related Projects

- [Birko.Data.Core](../Birko.Data.Core/) - Models and core types
- [Birko.Data.Stores](../Birko.Data.Stores/) - Store interfaces
- [Birko.Data.MongoDB.ViewModel](../Birko.Data.MongoDB.ViewModel/) - ViewModel repositories

## Filter-Based Bulk Operations

MongoDB stores support native filter-based update and delete:

- `Update(filter, PropertyUpdate<T>)` — Uses `Collection.UpdateMany()` with `Builders<T>.Update.Set()` definitions
- `Delete(filter)` — Uses `Collection.DeleteMany(filter)` directly
- `Update(filter, Action<T>)` — Read-modify-save fallback for complex mutations
- All operations respect `TransactionContext` when set, else the session a `MongoDbUnitOfWork` publishes for the store's
  database in the same async flow (TASK-700): stores on that database join the unit of work, as on SQL

## Choosing it by configuration (TASK-990)

`p.AddMongoDB()` registers this backend with `StoreFactory.Create` under the name `MongoDB`, so code that takes an
`IStoreFactory` runs on it without naming it. It takes MongoDB's own `mongodb://…/database` string, passed to the driver verbatim. The factory keeps one store per type. See
[Birko.Data.Stores — Choosing the backend by configuration](../Birko.Data.Stores/README.md).

## License

Part of the Birko Framework.
