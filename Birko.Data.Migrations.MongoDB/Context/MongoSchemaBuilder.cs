using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.Patterns.Schema;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Birko.Data.Migrations.MongoDB.Context
{
    public class MongoSchemaBuilder : ISchemaBuilder
    {
        // TASK-627: the chains handed out, so the runner can fail a migration that never called Build().
        private readonly SchemaBuildLedger _ledger = new();

        /// <inheritdoc />
        public System.Collections.Generic.IReadOnlyList<string> PendingBuilds => _ledger.Pending;

        private readonly IMongoDatabase _database;
        private readonly IClientSessionHandle? _session;

        // The session must be threaded to every operation for it to participate in the runner's
        // transaction — operations issued without the session commit immediately regardless of any
        // enclosing transaction (CR-C09).
        public MongoSchemaBuilder(IMongoDatabase database, IClientSessionHandle? session = null)
        {
            _database = database;
            _session = session;
        }

        public ICollectionBuilder CreateCollection(string name)
        {
            if (_session != null) _database.CreateCollection(_session, name);
            else _database.CreateCollection(name);
            return _ledger.Track(new MongoCollectionBuilder(name, _database), name);
        }

        public void DropCollection(string name)
        {
            if (_session != null) _database.DropCollection(_session, name);
            else _database.DropCollection(name);
        }

        public bool CollectionExists(string name)
        {
            var filter = new ListCollectionNamesOptions { Filter = Builders<BsonDocument>.Filter.Eq("name", name) };
            return (_session != null
                ? _database.ListCollectionNames(_session, filter)
                : _database.ListCollectionNames(filter)).Any();
        }

        public IIndexBuilder CreateIndex(string collectionName, string indexName)
        {
            return _ledger.Track(new MongoIndexBuilder(collectionName, indexName, _database, _session), collectionName, indexName);
        }

        public void DropIndex(string collectionName, string indexName)
        {
            var indexes = _database.GetCollection<BsonDocument>(collectionName).Indexes;
            if (_session != null) indexes.DropOne(_session, indexName);
            else indexes.DropOne(indexName);
        }

        public void AddField(string collectionName, FieldDescriptor field)
        {
            // MongoDB is schema-less — no-op
        }

        /// <summary>
        /// Removes the field from every document that has it (<c>$unset</c>), inside the migration's session when there is
        /// one, as <see cref="RenameField"/> does.
        /// </summary>
        /// <remarks>
        /// TASK-655: this was a no-op, so a migration that dropped a field was recorded as applied while every document
        /// kept it (measured). A schema-less store has nothing else to remove.
        /// </remarks>
        public void DropField(string collectionName, string fieldName)
        {
            var collection = _database.GetCollection<BsonDocument>(collectionName);
            var filter = Builders<BsonDocument>.Filter.Exists(fieldName);
            var update = Builders<BsonDocument>.Update.Unset(fieldName);
            if (_session != null) collection.UpdateMany(_session, filter, update);
            else collection.UpdateMany(filter, update);
        }

        public void RenameField(string collectionName, string oldName, string newName)
        {
            var collection = _database.GetCollection<BsonDocument>(collectionName);
            var update = Builders<BsonDocument>.Update.Rename(oldName, newName);
            if (_session != null) collection.UpdateMany(_session, Builders<BsonDocument>.Filter.Empty, update);
            else collection.UpdateMany(Builders<BsonDocument>.Filter.Empty, update);
        }

        private class MongoCollectionBuilder : ICollectionBuilder
        {
            private readonly string _name;
            private readonly IMongoDatabase _database;

            public MongoCollectionBuilder(string name, IMongoDatabase database)
            {
                _name = name;
                _database = database;
            }

            public ICollectionBuilder WithField(string name, FieldType type,
                bool isPrimary = false, bool isUnique = false,
                bool isRequired = false, int? maxLength = null,
                int? precision = null, int? scale = null,
                bool isAutoIncrement = false)
            {
                return this;
            }

            public ICollectionBuilder WithField(FieldDescriptor field)
            {
                InlineIndexes.Refuse(_name, field, "MongoDB"); // TASK-299: never accepted and dropped
                return this;
            }
        }

        private class MongoIndexBuilder : IIndexBuilder
        {
            private readonly string _collectionName;
            private readonly string _indexName;
            private readonly IMongoDatabase _database;
            private readonly IClientSessionHandle? _session;
            private readonly List<IndexFieldDefinition> _fields = new();
            private bool _unique;
            private bool _sparse;

            public MongoIndexBuilder(string collectionName, string indexName, IMongoDatabase database, IClientSessionHandle? session = null)
            {
                _collectionName = collectionName;
                _indexName = indexName;
                _database = database;
                _session = session;
            }

            public IIndexBuilder WithField(string name, bool descending = false, IndexFieldType fieldType = IndexFieldType.Standard)
            {
                _fields.Add(new IndexFieldDefinition(name, descending, fieldType));
                return this;
            }

            public IIndexBuilder Unique()
            {
                _unique = true;
                return this;
            }

            /// <summary>
            /// Honoured natively (TASK-274). This used to be <c>=> this</c>, so a migration's
            /// <c>.Sparse()</c> produced a full index — while <c>MongoDBIndexManager</c>, the other door onto
            /// the same feature, sets <c>Sparse</c> from <c>IndexDefinition.Sparse</c>. The two doors now
            /// agree.
            /// </summary>
            public IIndexBuilder Sparse()
            {
                _sparse = true;
                return this;
            }

            /// <summary>
            /// Refused (TASK-274): nothing consumes it on this backend. <c>MongoDBIndexManager</c> reads
            /// <c>Sparse</c> and <c>ExpireAfter</c> from an <c>IndexDefinition</c> and ignores
            /// <c>Properties</c>, so accepting a property here would discard it silently.
            /// </summary>
            public IIndexBuilder WithProperty(string key, object value)
                => throw Birko.Data.Patterns.Schema.IndexBuilderSupport.Unsupported(
                    "MongoDB",
                    $"index property '{key}'",
                    "this backend's index creation reads only the name, uniqueness, sparseness and TTL",
                    "Use Raw() for options this builder does not model.");

            // Public so it overrides the IIndexBuilder.Build() terminal (CR-C14): the internal version
            // was never reachable, so CreateIndex(...) created nothing (CR-H062). Uses the session when
            // present so the index creation joins the migration transaction (CR-C09).
            public void Build()
            {
                if (_fields.Count == 0) return;

                // SH-M203 (TASK-152): the field type was recorded and dropped, so a text, hashed or geo field built a plain
                // ascending index. The keys now come from the index manager's producer.
                var keys = Birko.Data.MongoDB.IndexManagement.MongoDBIndexManager.KeysFor(_fields.Select(f =>
                    new IndexField { Name = f.Name, IsDescending = f.Descending, FieldType = f.Type }));

                // TASK-274 — Sparse was dropped here, so a migration's .Sparse() got a full index while
                // the index-manager door honoured it. Both doors now set it.
                var options = new CreateIndexOptions { Name = _indexName, Unique = _unique, Sparse = _sparse };
                var model = new CreateIndexModel<BsonDocument>(keys, options);
                var indexes = _database.GetCollection<BsonDocument>(_collectionName).Indexes;
                if (_session != null) indexes.CreateOne(_session, model);
                else indexes.CreateOne(model);
            }

            private record IndexFieldDefinition(string Name, bool Descending, IndexFieldType Type);
        }
    }
}
