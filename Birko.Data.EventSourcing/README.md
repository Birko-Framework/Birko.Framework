# Birko.Data.EventSourcing

Decorator-style event sourcing for Birko stores. Wraps any `IStore<T>` / `IAsyncStore<T>` (including
the bulk variants) so every Create / Update / Delete also appends a `DomainEvent` to an `IEventStore`.
Reads pass through to the inner store. Replay APIs rebuild aggregate state from the event stream.

It also ships the **event store** itself: one `IAsyncEventStore` for whichever backend your `IStoreFactory` is configured
for, with native versions per backend in the `Birko.Data.EventSourcing.*` projects. It has no snapshot store and no
built-in projections.

## Features

- Record every state change as an immutable `DomainEvent` alongside the normal write
- Rebuild (`Replay`) an aggregate's state by folding its event stream
- Full event history per aggregate (`GetHistory`)
- Optional `currentUser` delegate, read at each write, stamping `UserGuid` on emitted events
- Composes into the `StoreWrapperBuilder` decorator chain (innermost)

## Dependencies

- Birko.Data.Core (`AbstractModel`, filters)
- Birko.Data.Stores (`IStore<T>` / `IAsyncStore<T>` / bulk variants, `IStoreWrapper<T>`)
- Birko.Configuration
- Birko.Serialization (`ISerializer`; defaults to `SystemJsonSerializer`)
- Birko.Time (`IDateTimeProvider`; defaults to `SystemDateTimeProvider`)

## The event store

```csharp
var factory = StoreFactory.Create(config["Store:Backend"], config["Store:ConnectionString"], p => p
    .AddSqLite().AddPostgreSQL().AddMongoDB());

IAsyncEventStore events = factory.GetEventStore(o => o.AddSql().AddMongoDB());

var next = await events.GetVersionAsync(aggregateId) + 1;
try
{
    await events.AppendAsync(new DomainEvent(aggregateId, next, "Renamed", json));
}
catch (EventStoreConcurrencyException)
{
    // another writer took this version first, in this or another process: reload and retry
}
```

| Backend | Event store | A batch of events |
|---|---|---|
| SQLite, PostgreSQL, MySQL, SQL Server | `SqlEventStore<DB>` (Birko.Data.EventSourcing.SQL, `o.AddSql()`) | one transaction |
| MongoDB | `MongoDBEventStore` (Birko.Data.EventSourcing.MongoDB, `o.AddMongoDB()`) | one transaction on a replica set or sharded cluster; the default store on a standalone server |
| RavenDB | `RavenDBEventStore` (Birko.Data.EventSourcing.RavenDB, `o.AddRavenDB()`) | one session |
| Cosmos DB | `CosmosDBEventStore` (Birko.Data.EventSourcing.CosmosDB, `o.AddCosmosDB()`) | one transactional batch, one aggregate per batch |
| Elasticsearch | `ElasticSearchEventStore` (Birko.Data.EventSourcing.ElasticSearch, `o.AddElasticSearch()`) | the default store, plus an index refresh per append |
| InMemory (tests) | the default `AsyncStoreEventStore` | the default store |
| JSON, XML | refused: they cannot turn away a write from a second process | — |

**A batch on the default store** (Elasticsearch, a standalone MongoDB, InMemory) is written one event at a time, and a
failed batch removes what it wrote. A process that dies partway leaves records that no read shows: a batch is visible
only once all its events are stored (TASK-1000). The next append to those versions clears them once they are older than
`AbandonedBatchLease` (default 30 s); before that it gets `EventStoreConcurrencyException`, because the batch may belong
to a writer that is still running. A single event is one write, as before.

## Usage

```csharp
using Birko.Data.EventSourcing.Stores;   // .WithEventSourcing, wrapper types
using Birko.Data.EventSourcing.Models;    // IEventSourced, EventSourcedAggregate

// 1. The entity implements IEventSourced (or extends EventSourcedAggregate).
public class Customer : AbstractModel, IEventSourced
{
    public long Version { get; set; }
    public string Name { get; set; } = string.Empty;
    // implement ApplyEvent / GetUncommittedEvents / MarkEventsAsCommitted / LoadFromEvents,
    // or inherit EventSourcedAggregate.
}

// 2. Wrap a raw store with your own IAsyncEventStore backend.
IAsyncEventStore eventStore = /* your backend (adapt a Birko store) */;
IAsyncBulkStore<Customer> raw = new MongoStore<Customer>(/* … */);

IAsyncBulkStore<Customer> store = raw.WithEventSourcing(eventStore); // same interface back

// 3. Writes append an event, then delegate to the inner store.
await store.CreateAsync(new Customer { Name = "Acme" });
// → eventStore.AppendAsync(DomainEvent("Created", …)) then raw.CreateAsync(…)

// 4. Replay / history (cast to the wrapper type).
var wrapper = (AsyncEventSourcingBulkStoreWrapper<IAsyncBulkStore<Customer>, Customer>)store;
Customer rebuilt = await wrapper.ReplayAsync(aggregateId);
var history = await wrapper.GetHistoryAsync(aggregateId);
```

## Change history: full or diff, cause, filtering (FEATURE-025)

A wrapped store records each write as an event. What an event holds and why it happened are chosen per store and per
block of work; everything is opt-in, and with no options a store records exactly what it always did.

### Full or diff mode

```csharp
var store = new AsyncEventSourcingBulkStoreWrapper<IAsyncBulkStore<Company>, Company>(inner, eventStore,
    options: new EventSourcingOptions
    {
        Updates = UpdatePayload.Diff,     // Full (default): the whole entity, as before
        SnapshotEvery = 100,              // in Diff: every 100th version is a full copy
        Mask = new[] { "PasswordHash" },  // recorded only as "changed", never with a value
        Ignore = new[] { "Session" },     // never recorded
    });
```

- **Full** (default): every event holds the whole entity, byte for byte as before (no metadata).
- **Diff**: an update reads the stored entity first and records only what changed: an `EntityDiff` of fields with their
  old and new values. Nested objects are followed field by field; list items with a `Guid` (or a `[DiffKey]` property)
  are matched by identity (added, removed, changed, reordered); plain lists are sets of values; a `[DiffOrdered]` list, or
  one whose items have no identity, is recorded whole. `Version`, `CreatedAt`, `UpdatedAt` and `PrevUpdatedAt` never count.
  An update that changes nothing appends no event and keeps the version (the entity is still saved). Create events stay
  full; delete events are unchanged.
- Each event says what it holds in its metadata (`EventMetadata.Read(e).Payload`: `Full`, `Diff` or `Snapshot`); an event
  with no metadata, such as every event written before FEATURE-025, is a full entity.

### Rebuilding

`await store.RebuildAsync(id)` (or `RebuildAsync(id, toVersion)`) rebuilds the entity from its events: full, diff and mixed
histories alike, starting at the latest full state, so a store with `SnapshotEvery = 100` applies at most 99 diffs.
`ReplayAsync` stays the aggregate's own `LoadFromEvents`.

`await store.RestoreAsync(id, toVersion)` (or `Restore`) puts a record back to an earlier version by writing that state as
a new update under a cause named `restore`: the history gains a change and loses none. Ignored and masked fields were never
recorded, so they keep their current values and `RestoreResult.NotRestored` names them; nothing is written when the record
already has that state.

`await store.UndoCauseAsync(cause)` (or `UndoCause`) undoes what one cause run did to the store's records, newest change
first: each changed field goes back to its old value, a record it deleted comes back as it was before the delete, and a
record it created is deleted. Whatever changed since is left alone and listed in `UndoResult.Conflicts` (a field: the value
the cause wrote and the value now; a record: why). The undo is written under its own cause, `undo <name>`, so
`UndoCauseAsync(result.UndoCause)` takes it back. Ignored and masked fields keep their current values, or their default on a
recreated record (`NotRestorable`). A cause that wrote to several stores is undone through each store's wrapper; each skips
the others' records (`Skipped`).

### Why it happened: the cause

```csharp
using (EventCauseScope.Begin("RPO import",
    parameters: new Dictionary<string, string?> { ["batch"] = "42" },
    context: new Dictionary<string, string?> { ["file"] = "rpo-2026-12-29.csv" }))
{
    await importer.RunAsync();   // every event written in here is named "RPO import"
}
```

Every event a wrapper writes inside the scope is named after the cause, and its metadata holds the operation (created,
updated, deleted) and the cause's parameters and context. The cause flows across awaits and into work started inside the
scope; the innermost scope wins. With **Birko.CQRS.EventSourcing**, `services.AddCommandCauses()` opens a cause named after
each command, recording only its `[RecordInCause]` properties.

Each run of a cause has its own id and start time, recorded with it, so two days' "RPO import" runs are told apart.
`eventStore.ReadCauseAsync(cause)` returns the events of exactly that run, across records, on any event store (take the
cause from an event's `EventMetadata.Read(e).Cause`).

### Leaving fields out

`[EventIgnore]` (or `Ignore`) keeps a field out of every event; `[EventMask]` (or `Mask`) records it only as changed, with no
value. Paths are property names, dotted for nested objects; inside a list they name the items' property (`Members.Email`).

**The limit:** a value that is not recorded cannot come back. A rebuilt entity (and an undo, later) has ignored and masked
fields at their default.

### From a diff to your own notices

The framework records generic changes; naming them in a product's vocabulary is the consumer's rule over the diff (D5):

```csharp
IEnumerable<string> Notices(IEvent e)
{
    if (EventMetadata.Read(e).Payload != EventPayloadKind.Diff) yield break;
    var diff = serializer.Deserialize<EntityDiff>(e.EventData)!;
    foreach (var change in diff.Changes)
    {
        if (change.Path is ["Name"]) yield return $"name changed from {change.OldValue} to {change.NewValue}";
        else if (change.Path is ["Officers"] && change.Kind == FieldChangeKind.ItemAdded) yield return "officer appointed";
        else if (change.Path is ["Officers", _, "Role"]) yield return "officer's role changed";
        else if (change.Masked) yield return $"{string.Join(".", change.Path)} changed";   // no values: masked
    }
}
```

Event-bus subscribers read the same through `DomainEventPublished.GetMetadata()`, `ReadDiff()` and `ReadEntity<T>()`.

## API Reference

### Events (`Events/`)
- **`IEvent`** — domain-event contract: `EventGuid`, `AggregateGuid`, `Version`, `EventType`
  (`"Created"` / `"Updated"` / `"Deleted"`), `OccurredAt`, `EventData` (serialized entity), `Metadata?`, `UserGuid?`.
- **`DomainEvent`** — default `IEvent` implementation.
- **`IEventStore` / `IAsyncEventStore`** — the backend contract the wrappers consume:
  `Append`/`AppendRange`, `Read(aggregateId)`, `ReadUpToVersion` / `ReadFromVersion`, `GetVersion`,
  `ReadAllFrom(DateTime)` (async variants take a `CancellationToken`). No concrete implementation ships here.

### Models (`Models/`)
- **`IEventSourced`** — `Version`, `ApplyEvent`, `GetUncommittedEvents`, `MarkEventsAsCommitted`, `LoadFromEvents`.
- **`EventSourcedAggregate`** — default base class buffering uncommitted events.

### Stores (`Stores/`)
- **`EventSourcingStoreWrapper<TStore,T>`** / **`AsyncEventSourcingStoreWrapper<TStore,T>`**
- **`EventSourcingBulkStoreWrapper<TStore,T>`** / **`AsyncEventSourcingBulkStoreWrapper<TStore,T>`**
  (each also implements `IStoreWrapper<T>`; constraint `T : AbstractModel, IEventSourced`;
  ctor `(innerStore, eventStore, ISerializer? = null, IDateTimeProvider? = null)`; expose `Replay`/`GetHistory`).
- **`.WithEventSourcing(eventStore, …)`** — extension per store interface; returns the same interface.

## Filter-Based Bulk Operations

The bulk wrappers record events for filter-based bulk operations by reading the matching entities and
raising per-entity events (no native UpdateByQuery / filter-delete optimization):
- `Update(filter, PropertyUpdate<T>)` — read-modify-save, one `Updated` event per entity
- `Update(filter, Action<T>)` — read-modify-save with event recording
- `Delete(filter)` — read-then-delete, one `Deleted` event per entity

## Notes

- Events are appended **before** the inner write; atomicity (transaction / outbox) is the event-store
  backend's responsibility.
- Only `"Created"` / `"Updated"` / `"Deleted"` are emitted; custom event types require raising via
  `eventStore.Append` directly or a custom wrapper.
- Not included: a sync event store implementation, a snapshot store, and projections. See `CLAUDE.md` for the
  full component/architecture notes and `Birko.EventBus.EventSourcing` for replay/event-bus glue.

## Related Projects

- [Birko.Data.Core](../Birko.Data.Core/) — models and core types
- [Birko.Data.Stores](../Birko.Data.Stores/) — store interfaces
- [Birko.Data.Composition](../Birko.Data.Composition/) — `StoreWrapperBuilder` decorator chain

## License

Part of the Birko Framework.
