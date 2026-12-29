# Event Sourcing Guide

## Overview

Birko.Data.EventSourcing implements the event sourcing pattern where state changes are stored as a sequence of immutable events. Instead of storing current state, the system stores every change and reconstructs state by replaying events.

## Core Components

### Event

```csharp
public class Event
{
    public Guid Id { get; }
    public Guid EntityGuid { get; }     // Aggregate ID
    public string EventType { get; }   // Discriminator
    public DateTime Timestamp { get; }
    public long Version { get; }       // Ordering within a stream
    public string Data { get; }        // Serialized event data
}
```

### Built-in Event Types

```csharp
public class CreatedEvent<T> : Event { }
public class UpdatedEvent<T> : Event { }
public class DeletedEvent<T> : Event { }
```

### EventStream

A collection of events for a single aggregate, ordered by version.

### EventSnapshot

Periodic state snapshot for performance — avoids replaying the entire event history.

## Event Store

`IAsyncEventStore` (Birko.Data.EventSourcing) appends events with per-aggregate versions and reads them back:
- an aggregate's history: all of it, up to a version, or from a version;
- its current version;
- every event from a point in time.

A second writer of a version that is already taken, in this process or another, gets
`EventStoreConcurrencyException`, and nothing from its batch is kept.

Get one for whichever backend is configured, without naming it in application code:

```csharp
var factory = StoreFactory.Create(backend, connectionString, p => p.AddSqLite().AddMongoDB().AddCosmosDB());
IAsyncEventStore events = factory.GetEventStore(o => o.AddSql().AddMongoDB().AddCosmosDB());
```

It follows the store pattern:
- `AbstractAsyncEventStore` is the contract.
- `AsyncStoreEventStore` is a default over any store. Its concurrency comes from a record id derived from aggregate and
  version.
- Each backend that does better natively has its own version:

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

## Store wrappers

`.WithEventSourcing(eventStore)` wraps any Birko store, so each Create, Update and Delete also appends a `DomainEvent`
(`EventSourcingStoreWrapper` and its async and bulk variants). `Replay` and `GetHistory` rebuild an aggregate.

## Usage

### Define Domain Events

```csharp
public class CustomerCreatedEvent : CreatedEvent<Customer>
{
    public string Name { get; set; }
    public string Email { get; set; }
}

public class CustomerEmailChangedEvent : UpdatedEvent<Customer>
{
    public string OldEmail { get; set; }
    public string NewEmail { get; set; }
}
```

### Store Events

```csharp
var store = new AsyncEventStore<Customer>(underlyingStore);

var @event = new CustomerCreatedEvent
{
    EntityGuid = customerId,
    Name = "John Doe",
    Email = "john@example.com"
};

await store.AppendEventAsync(@event);
```

### Rebuild State from Events

```csharp
public Customer Read(Guid id)
{
    var events = eventStore.GetEvents(id);
    var customer = new Customer();
    foreach (var @event in events)
    {
        Apply(customer, @event);
    }
    return customer;
}

private void Apply(Customer customer, Event @event)
{
    switch (@event)
    {
        case CustomerCreatedEvent created:
            customer.Name = created.Name;
            customer.Email = created.Email;
            break;
        case CustomerEmailChangedEvent emailChanged:
            customer.Email = emailChanged.NewEmail;
            break;
    }
}
```

### Temporal Queries

Query state at any point in time:

```csharp
public Customer GetAtTime(Guid id, DateTime timestamp)
{
    var events = eventStore.GetEvents(id)
        .Where(e => e.Timestamp <= timestamp);
    return Rebuild(events);
}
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

## Best Practices

1. **Events are immutable** — never modify stored events
2. **Version events** — plan for schema evolution from the start
3. **Use snapshots** — for aggregates with long event histories, snapshot periodically
4. **Idempotent replay** — event application must produce the same state regardless of replay count
5. **Small events** — store only what changed, not the entire entity state

## See Also

- [Birko.Data.EventSourcing](https://github.com/Birko-Framework/Birko.Framework/tree/main/Birko.Data.EventSourcing)
