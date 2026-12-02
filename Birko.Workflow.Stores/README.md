# Birko.Workflow.Stores

Persist [Birko.Workflow](../Birko.Workflow/README.md) instances on any backend that has a Birko store factory: SQLite,
PostgreSQL, MySQL, SQL Server, MongoDB, RavenDB, Cosmos DB, Elasticsearch, JSON, XML or InMemory.

## Features

- One `IWorkflowInstanceStore<TData>` implementation, `FactoryWorkflowInstanceStore<TData>`, for every backend
- Upsert by instance id; a save onto another workflow's instance is refused
- Finds by state, status or workflow name, scoped to the workflow, newest first
- `InitAsync` / `DestroyAsync` for the table, collection or index
- Payload and history serialized through `ISerializer` (camelCase System.Text.Json by default)

## Usage

```csharp
using Birko.Data.Stores;
using Birko.Workflow.Stores;

var factory = StoreFactory.Create("PostgreSQL", connectionString, p => p.AddPostgreSQL());
var store = new FactoryWorkflowInstanceStore<OrderData>(factory);
await store.InitAsync();

await store.SaveAsync("OrderApproval", instance);
var pending = await store.FindByStateAsync("OrderApproval", "Submitted");
```

## Running tests

```sh
cd tests/Birko.Workflow.Stores.Tests
dotnet test --nologo
```

## License

See the repository's root `LICENSE`.
