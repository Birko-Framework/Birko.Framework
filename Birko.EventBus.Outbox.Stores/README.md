# Birko.EventBus.Outbox.Stores

A durable transactional outbox on any backend whose store has a compare-and-set. The outbox write shares the business
write's transaction on SQLite, PostgreSQL, MySQL, SQL Server, MongoDB and RavenDB. Cosmos DB, Elasticsearch and InMemory
need an explicit `allowNonTransactional: true`. JSON and XML are refused.

```csharp
var factory = StoreFactory.Create("PostgreSQL", connectionString, p => p.AddPostgreSQL());
services.AddOutbox(factory, o => o.MaxAttempts = 5);   // FactoryOutboxStore + processor + hosted service
services.AddOutboxEventBus();
```

Publish the event inside the business write's unit of work, on the same database, for the outbox promise to hold. See
[docs/event-bus.md](../Birko.Framework/docs/event-bus.md).

## License

See the repository's root `LICENSE`.
