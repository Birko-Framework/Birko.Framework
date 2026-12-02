# Birko.Data.Sync

Data synchronization framework for keeping data in sync across storage backends in the Birko Framework.

## Features

- Bidirectional and unidirectional sync modes
- Conflict detection and resolution (LastWriteWins, SourceWins, TargetWins, Custom)
- Batch processing with configurable batch size
- Sync metadata tracking (version, source, timestamp)
- Provider-specific implementations

## Installation

```bash
dotnet add package Birko.Data.Sync
```

## Dependencies

- Birko.Data.Core (AbstractModel)
- Birko.Data.Stores (store interfaces, Settings)

## Usage

```csharp
using Birko.Data.Sync;

var sync = new DataSync<Product>(
    sourceStore: sqlStore,
    targetStore: elasticStore,
    syncLog: syncLogStore
);

sync.Mode = SyncMode.Bidirectional;
sync.ConflictResolution = ConflictResolution.LastWriteWins;
sync.BatchSize = 1000;

await sync.SynchronizeAsync();
```

## API Reference

### Stores

- **SyncStore\<T\>** / **AsyncSyncStore\<T\>** - Synchronization stores

### Models

- **SyncEntity** - Base entity with sync metadata (SyncedAt, SyncSource, SyncVersion)
- **SyncConflict** - Represents a sync conflict
- **SyncBatch** - Batch of sync operations

## Knowledge store

`AsyncSyncKnowledgeStore` keeps sync knowledge on any backend with a Birko store factory:

```csharp
var knowledge = new AsyncSyncKnowledgeStore(StoreFactory.Create("PostgreSQL", connectionString, p => p.AddPostgreSQL()));
var provider = new AsyncSyncProvider<IAsyncBulkStore<Product>, Product, SyncKnowledgeItem>(local, remote, knowledge);
```

- [Birko.Data.Sync.Tenant](../Birko.Data.Sync.Tenant/) - Tenant-aware sync

## License

Part of the Birko Framework.
