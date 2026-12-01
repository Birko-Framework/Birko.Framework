using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.Stores;
using Birko.Security.OAuth.Server.Models;
using Birko.Security.OAuth.Server.Models.Persistence;

namespace Birko.Security.OAuth.Server.Stores.Factory;

/// <summary>
/// The indexes the OAuth factory stores look values up by (TASK-1023), created through the factory's
/// <see cref="IIndexingStoreFactory"/> capability where it has one (the SQL providers and MongoDB). Cosmos DB and
/// Elasticsearch index every field already; InMemory has nothing to index.
/// </summary>
/// <remarks>
/// <para>
/// None is unique: they serve lookups, and a unique one would be a new constraint on existing data. The client id, token
/// hash and refresh family carry the names the SQLite OAuth package gave them, so a database it created already has
/// those three and they are left as they are.
/// </para>
/// <para>
/// Each factory store ensures its own on first use and reports a failure to the callback given to
/// <c>AddOAuthServerStores</c> without failing the store (rule 49: a lazy ensure degrades and reports). A host that wants
/// to know at startup calls <see cref="EnsureAsync"/>, which throws.
/// </para>
/// </remarks>
public static class OAuthServerStoreIndexes
{
    private static IndexDefinition Index(string name, params string[] fields) =>
        new() { Name = name, Fields = fields.Select(IndexField.Ascending).ToArray() };

    /// <summary>The indexes per stored type.</summary>
    public static IReadOnlyDictionary<Type, IReadOnlyList<IndexDefinition>> Declared { get; } =
        new Dictionary<Type, IReadOnlyList<IndexDefinition>>
        {
            [typeof(OAuthClientEntity)] = new[]
            {
                Index("ix_oauth_clients_client_id", nameof(OAuthClientEntity.ClientId)),
                Index("ix_oauth_clients_name", nameof(OAuthClientEntity.Name)),
            },
            [typeof(RefreshTokenEntity)] = new[]
            {
                Index("ix_oauth_refresh_tokens_hash", nameof(RefreshTokenEntity.TokenHash)),
                Index("ix_oauth_refresh_tokens_family", nameof(RefreshTokenEntity.ClientId), nameof(RefreshTokenEntity.UserId)),
            },
            [typeof(AuthorizationCode)] = new[]
            {
                Index("ix_oauth_auth_codes_code", nameof(AuthorizationCode.Code)),
            },
            [typeof(DeviceCodeRecord)] = new[]
            {
                Index("ix_oauth_device_codes_device_code", nameof(DeviceCodeRecord.DeviceCode)),
                Index("ix_oauth_device_codes_user_code", nameof(DeviceCodeRecord.UserCode)),
            },
            [typeof(ConsentRecord)] = new[]
            {
                Index("ix_oauth_consents_user_client", nameof(ConsentRecord.UserId), nameof(ConsentRecord.ClientId)),
            },
        };

    /// <summary>
    /// Creates every OAuth table and its indexes now, on a factory that can index; a no-op on one that cannot.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="factory"/> is null.</exception>
    /// <exception cref="AggregateException">One or more indexes could not be created; each inner exception is one.</exception>
    public static async Task EnsureAsync(IStoreFactory factory, CancellationToken ct = default)
    {
        if (factory == null) throw new ArgumentNullException(nameof(factory));
        if (factory is not IIndexingStoreFactory indexing) return;

        // Every type is attempted: one that throws (a table in a schema, the server gone) is collected, not the end.
        var failures = new List<IndexEnsureFailure>();
        failures.AddRange(await CollectAsync<OAuthClientEntity>(factory, indexing, ct).ConfigureAwait(false));
        failures.AddRange(await CollectAsync<RefreshTokenEntity>(factory, indexing, ct).ConfigureAwait(false));
        failures.AddRange(await CollectAsync<AuthorizationCode>(factory, indexing, ct).ConfigureAwait(false));
        failures.AddRange(await CollectAsync<DeviceCodeRecord>(factory, indexing, ct).ConfigureAwait(false));
        failures.AddRange(await CollectAsync<ConsentRecord>(factory, indexing, ct).ConfigureAwait(false));
        if (failures.Count > 0)
            throw new AggregateException(
                "The OAuth store indexes could not all be created: " + string.Join("; ", failures),
                failures.Select(f => f.Error));
    }

    private static async Task<IReadOnlyList<IndexEnsureFailure>> CollectAsync<T>(
        IStoreFactory factory, IIndexingStoreFactory indexing, CancellationToken ct) where T : AbstractModel
    {
        try
        {
            return await EnsureOneAsync<T>(factory, indexing, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new[] { AllOf<T>(ex) };
        }
    }

    internal static async Task<IReadOnlyList<IndexEnsureFailure>> EnsureOneAsync<T>(
        IStoreFactory factory, IIndexingStoreFactory indexing, CancellationToken ct) where T : AbstractModel
    {
        await factory.GetAsyncStore<T>().InitAsync(ct).ConfigureAwait(false);
        return await indexing.EnsureIndexesAsync(typeof(T), Declared[typeof(T)], ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A failure of the whole ensure for <typeparamref name="T"/>. Its scope is empty: the backend names the storage, and
    /// a guess here could name the wrong table (a SQL registration renames it).
    /// </summary>
    internal static IndexEnsureFailure AllOf<T>(Exception ex) => new(typeof(T), "(all)", string.Empty, ex);
}

/// <summary>
/// One factory store's lazy index ensure (TASK-1023), on the first call that reaches the store, on its own task (one
/// caller's cancellation does not cancel it for the others), and never thrown out of the store.
/// </summary>
/// <remarks>
/// <para>
/// When the whole ensure throws (the server unreachable, a lock timeout), the next call tries again. Indexes the backend
/// reported it could not build (a column that cannot be an index key) are not retried in this process, so failing DDL
/// is not re-run on every request; the next process start tries them again (rule 49). <see cref="Reset"/>, called when
/// the store destroys its storage, makes the next call ensure from scratch.
/// </para>
/// <para>
/// A failure goes to the callback given to <c>AddOAuthServerStores</c>; without one, to <see cref="Trace.TraceWarning(string)"/>,
/// so it is never only swallowed. A throwing callback breaks nothing (rule 25).
/// </para>
/// </remarks>
internal sealed class LazyStoreIndexes<T> where T : AbstractModel
{
    private readonly IStoreFactory _factory;
    private readonly Action<IndexEnsureFailure> _onFailure;
    private readonly object _gate = new();
    private Task? _run;

    public LazyStoreIndexes(IStoreFactory factory, Action<IndexEnsureFailure>? onFailure)
    {
        _factory = factory;
        _onFailure = onFailure ?? (f => Trace.TraceWarning("Birko OAuth server store index not created: " + f));
    }

    /// <summary>
    /// Completes when the ensure has run (or at once on a factory that cannot index). <paramref name="ct"/> stops only this
    /// caller's wait; the ensure goes on for the others.
    /// </summary>
    public Task EnsureAsync(CancellationToken ct = default)
    {
        if (_factory is not IIndexingStoreFactory indexing) return Task.CompletedTask;
        Task run;
        lock (_gate) run = _run ??= RunAsync(indexing);
        return ct.CanBeCanceled ? run.WaitAsync(ct) : run;
    }

    /// <summary>Forgets the ensure, so the next call runs it again (after the storage was dropped).</summary>
    public void Reset()
    {
        lock (_gate) _run = null;
    }

    private async Task RunAsync(IIndexingStoreFactory indexing)
    {
        // Yield first, so _run holds this task before the body can Reset it: an ensure that throws synchronously (a
        // connection refused at once) would otherwise Reset before the assignment, and the retry would never happen.
        await Task.Yield();
        IReadOnlyList<IndexEnsureFailure> failures;
        try
        {
            failures = await OAuthServerStoreIndexes.EnsureOneAsync<T>(_factory, indexing, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // The store itself still works without its indexes (scans), so the failure is reported, not thrown (rule 49),
            // and the next call tries again: this was the attempt failing, not an index.
            failures = new[] { OAuthServerStoreIndexes.AllOf<T>(ex) };
            Reset();
        }
        foreach (var failure in failures)
        {
            try { _onFailure(failure); }
            catch { /* the report survives its own handler (rule 25) */ }
        }
    }
}
