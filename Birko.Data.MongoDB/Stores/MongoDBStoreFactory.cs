using System;
using System.Linq;
using Birko.Data.Stores;

namespace Birko.Data.MongoDB.Stores
{
    /// <summary>
    /// The MongoDB <see cref="IStoreFactory"/> (TASK-990), chosen by the backend name <see cref="Name"/>. One store per
    /// type, held by the factory: a store builds its own client when given settings, so a store per call would be a client
    /// per call.
    /// </summary>
    public sealed class MongoDBStoreFactory : SettingsStoreFactory<Settings>, Birko.Data.Patterns.IndexManagement.IIndexingStoreFactory
    {
        /// <summary>The backend name this factory registers under.</summary>
        public const string Name = "MongoDB";

        public MongoDBStoreFactory(Settings settings) : base(Name, settings)
        {
            if (string.IsNullOrWhiteSpace(settings.Name))
                throw new ArgumentException($"Store backend '{Name}' needs a database name in Settings.Name.", nameof(settings));
        }

        /// <summary>
        /// MongoDB's own connection string, <c>mongodb://…/database</c> or <c>mongodb+srv://…/database</c>, used verbatim
        /// (every option it carries reaches the driver). The database is the one in its path and is required: the stores
        /// of one factory share it.
        /// </summary>
        public static Settings ParseConnectionString(string? connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString)
                || !(connectionString.StartsWith("mongodb://", StringComparison.OrdinalIgnoreCase)
                     || connectionString.StartsWith("mongodb+srv://", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Store backend '{Name}' takes MongoDB's own connection string (mongodb://host/database).", nameof(connectionString));

            global::MongoDB.Driver.MongoUrl url;
            try { url = global::MongoDB.Driver.MongoUrl.Create(connectionString); }
            catch (Exception ex) when (ex is global::MongoDB.Driver.MongoConfigurationException or FormatException)
            {
                throw new ArgumentException($"Store backend '{Name}' could not read its connection string: {ex.Message}", nameof(connectionString), ex);
            }
            if (string.IsNullOrEmpty(url.DatabaseName))
                throw new ArgumentException($"Store backend '{Name}' needs the database in the connection string's path (mongodb://host/database).", nameof(connectionString));

            // Location and UserName feed GetId, which keys the cached client: two strings for different servers or users
            // must not share one.
            return new Settings
            {
                // MongoServerAddress.ToString() is the type name, not host:port: every string would get one Location.
                Location = string.Join(",", url.Servers.Select(s => $"{s.Host}:{s.Port}")),
                Name = url.DatabaseName,
                UserName = url.Username ?? string.Empty,
                RawConnectionString = connectionString,
            };
        }

        /// <inheritdoc />
        protected override IAsyncBulkStore<T> NewStore<T>()
        {
            var store = new AsyncMongoDBStore<T>();
            store.SetSettings(BackendSettings);
            return store;
        }

        /// <inheritdoc />
        /// <remarks>
        /// The scope is the type's collection as its stores name it (<see cref="Birko.Data.Models.StorageName.Of"/>), created
        /// with its first index, so the store need not be initialised. Each field is a property name, resolved to its
        /// stored element name through the type's BSON class map (a <c>[BsonElement]</c> rename, the id as <c>_id</c>); a
        /// name the class map does not know is refused, as a failure, rather than indexing a field no document has. The
        /// indexes are created through the client of the factory's own store for the type, so no second client is opened.
        /// </remarks>
        public async System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<Birko.Data.Patterns.IndexManagement.IndexEnsureFailure>> EnsureIndexesAsync(
            Type modelType, System.Collections.Generic.IReadOnlyList<Birko.Data.Patterns.IndexManagement.IndexDefinition> indexes,
            System.Threading.CancellationToken ct = default)
        {
            if (modelType is null) throw new ArgumentNullException(nameof(modelType));
            if (indexes is null) throw new ArgumentNullException(nameof(indexes));
            if (!typeof(Birko.Data.Models.AbstractModel).IsAssignableFrom(modelType))
                throw new ArgumentException($"{modelType.Name} is not a model this factory stores.", nameof(modelType));

            var store = typeof(MongoDBStoreFactory).GetMethod(nameof(GetAsyncStore))!.MakeGenericMethod(modelType).Invoke(this, null);
            var client = (store as IMongoConnectedStore)?.Client
                ?? throw new InvalidOperationException($"The MongoDB store for {modelType.Name} has no client.");

            var scope = Birko.Data.Models.StorageName.Of(modelType);
            var classMap = global::MongoDB.Bson.Serialization.BsonClassMap.LookupClassMap(modelType);
            var manager = new Birko.Data.MongoDB.IndexManagement.MongoDBIndexManager(client);
            var failures = new System.Collections.Generic.List<Birko.Data.Patterns.IndexManagement.IndexEnsureFailure>();
            foreach (var declared in indexes)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var index = WithElementNames(declared, classMap, modelType);
                    await manager.CreateAsync(index, scope, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    failures.Add(new(modelType, declared.Name, scope, ex));
                }
            }
            return failures;
        }

        /// <summary><paramref name="index"/> with each property name replaced by its stored element name.</summary>
        /// <exception cref="ArgumentException">A field names no member of the type's class map.</exception>
        private static Birko.Data.Patterns.IndexManagement.IndexDefinition WithElementNames(
            Birko.Data.Patterns.IndexManagement.IndexDefinition index, global::MongoDB.Bson.Serialization.BsonClassMap classMap, Type modelType)
        {
            var fields = new System.Collections.Generic.List<Birko.Data.Patterns.IndexManagement.IndexField>();
            foreach (var f in index.Fields)
            {
                var member = classMap.AllMemberMaps.FirstOrDefault(m => m.MemberName == f.Name)
                    ?? throw new ArgumentException($"Index '{index.Name}' names '{f.Name}', which {modelType.Name} does not store.");
                fields.Add(new Birko.Data.Patterns.IndexManagement.IndexField
                {
                    Name = member.ElementName,
                    IsDescending = f.IsDescending,
                    FieldType = f.FieldType,
                });
            }
            return new Birko.Data.Patterns.IndexManagement.IndexDefinition
            {
                Name = index.Name,
                Fields = fields,
                Unique = index.Unique,
                Sparse = index.Sparse,
                ExpireAfter = index.ExpireAfter,
                Properties = index.Properties,
                WhereNotNull = index.WhereNotNull,
                WhereNull = index.WhereNull,
            };
        }
    }

    /// <summary>Registers MongoDB with <see cref="Birko.Data.Stores.StoreFactory"/> (TASK-990).</summary>
    public static class MongoDBStoreProviders
    {
        /// <summary>Adds the <c>MongoDB</c> backend: the connection string is <c>mongodb://…/database</c>.</summary>
        public static StoreProviders AddMongoDB(this StoreProviders providers)
            => providers.Add<Settings>(MongoDBStoreFactory.Name, MongoDBStoreFactory.ParseConnectionString, s => new MongoDBStoreFactory(s));
    }
}
