using System;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Birko.Data.Models
{
    /// <summary>
    /// The name a type's documents are stored under on MongoDB, Cosmos DB and Elasticsearch (TASK-1024): the BCL
    /// <see cref="TableAttribute"/>'s name when the type carries one (<c>schema.name</c> when it names a schema), else the
    /// class name. The one producer of that name, so a store, its views and its index helpers cannot disagree, and a
    /// model has the name SQL gives it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An explicit name configured on a store (a MongoDB collection name, a Cosmos DB container name, Elasticsearch
    /// <c>IndexSettings</c>) still wins; this is the default it falls back to. Read as SQL reads it: on the type itself,
    /// since <see cref="TableAttribute"/> is not inherited. A schema is kept as a <c>schema.</c> prefix, so two types SQL
    /// keeps apart by schema never share a collection. Birko.Data.SQL's own <c>Table</c> attribute and its fluent
    /// registrations are not read: the NoSQL packages do not reference Birko.Data.SQL. A name the backend cannot store
    /// (a <c>/</c> on Cosmos DB, a <c>$</c> on MongoDB) is passed through, and the backend refuses it.
    /// </para>
    /// <para>RavenDB does not use it: its collection name is part of every document id, so renaming orphans documents.</para>
    /// </remarks>
    public static class StorageName
    {
        // Weak keys: a type from a collectible load context (a plugin) can still unload (TASK-1024 review).
        private static readonly ConditionalWeakTable<Type, string> Cache = new();

        /// <summary>The storage name of <paramref name="type"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        public static string Of(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return Cache.GetValue(type, static t =>
                t.GetCustomAttribute<TableAttribute>(inherit: false) is { Name: { Length: > 0 } name } table
                    ? (string.IsNullOrEmpty(table.Schema) ? name : table.Schema + "." + name)
                    : t.Name);
        }
    }
}
