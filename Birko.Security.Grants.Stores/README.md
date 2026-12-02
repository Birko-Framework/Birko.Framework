# Birko.Security.Grants.Stores

Store Birko.Security.Grants' grants and invitations on any backend whose store can claim atomically: SQLite,
PostgreSQL, MySQL, SQL Server, MongoDB, RavenDB, Cosmos DB, Elasticsearch, or InMemory. JSON and XML are refused.

```csharp
var factory = StoreFactory.Create("PostgreSQL", connectionString, p => p.AddPostgreSQL());
services.AddSingleton<IResourceGrantStore>(new FactoryResourceGrantStore(factory));
services.AddSingleton<IInvitationStore>(new FactoryInvitationStore(factory));
await GrantStoreIndexes.EnsureAsync(factory);   // at startup
```

## License

See the repository's root `LICENSE`.
