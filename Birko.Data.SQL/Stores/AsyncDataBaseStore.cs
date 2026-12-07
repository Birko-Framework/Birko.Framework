using Birko.Data.SQL.Connectors;
using Birko.Data.Stores;
using Birko.Configuration;
using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.UnitOfWork;

namespace Birko.Data.SQL.Stores
{
    /// <summary>
    /// Async version of DataBaseStore for basic database operations.
    /// Provides core async CRUD functionality without bulk operations.
    /// For bulk operations, use <see cref="AsyncDataBaseBulkStore{DB, T}"/> instead.
    /// </summary>
    /// <typeparam name="DB">The type of database connector, must inherit from <see cref="AbstractConnector"/>.</typeparam>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class AsyncDataBaseStore<DB, T>
        : AbstractAsyncStore<T>
        , ISettingsStore<ISettings>
        , ISettingsStore<PasswordSettings>
        , IAsyncTransactionalStore<T, SqlTransactionContext>
        , Birko.Data.Stores.IRetryableWriteStore
        , ISqlConnectedStore
        , IAsyncConditionalUpdateStore<T>
        where T : Models.AbstractModel
        where DB : AbstractConnector
    {
        /// <summary>
        /// Gets the database connector.
        /// </summary>
        public DB? Connector { get; protected set; }

        AbstractConnector? ISqlConnectedStore.Connector => Connector;

        /// <summary>
        /// Gets the connector as an async connector for native async operations.
        /// Returns null if the connector does not support native async.
        /// </summary>
        protected AbstractAsyncConnector? AsyncConnector => Connector as AbstractAsyncConnector;

        /// <inheritdoc />
        public SqlTransactionContext? TransactionContext { get; private set; }

        /// <summary>
        /// Sets the transaction this store's operations participate in, or null to clear.
        /// </summary>
        /// <remarks>
        /// This is store INSTANCE state — matching <c>AsyncMongoDBStore</c>, <c>AsyncRavenDBStore</c> and
        /// <c>AsyncCosmosDBStore</c> — and is therefore safe only while the store itself is per-scope.
        /// It deliberately no longer calls <c>Connector.SetExternalTransaction</c>: connectors are cached
        /// process-wide per (type, settings id), so that call published one caller's transaction to every
        /// concurrent caller against the same database.
        /// <para>
        /// For a singleton store, or for a boundary spanning several stores, prefer
        /// <see cref="SqlUnitOfWork"/>, which publishes an <see cref="AmbientSqlTransaction"/> scope that
        /// travels with the async flow and needs no per-store call.
        /// </para>
        /// </remarks>
        public void SetTransactionContext(SqlTransactionContext? context)
        {
            TransactionContext = context;
        }

        /// <summary>
        /// TASK-694: runs a write a caller may retry inside a savepoint where a refusal would abort the active
        /// transaction (PostgreSQL), so the re-check and the retry can run in it.
        /// </summary>
        public Task RunRetryableAsync(Func<Task> write, CancellationToken ct = default)
            => SqlRetryableWrite.RunAsync(Connector, TransactionContext, write, ct);

        /// <inheritdoc cref="RunRetryableAsync"/>
        public void RunRetryable(Action write) => SqlRetryableWrite.Run(Connector, TransactionContext, write);

        /// <summary>
        /// Publishes <see cref="TransactionContext"/> for the duration of one operation, so the connector
        /// runs it on that transaction. Returns null (and costs nothing) when no context is set.
        /// </summary>
        /// <remarks>
        /// Routing the per-store door through the same ambient mechanism the unit of work uses is what
        /// stops the two disagreeing about what "inside a transaction" means.
        /// </remarks>
        protected IDisposable? EnterTransactionScope()
        {
            var context = TransactionContext;
            if (context == null || Connector == null)
            {
                return null;
            }
            return AmbientSqlTransaction.Enter(Connector.Settings.GetId(), context.Connection, context.Transaction);
        }

        /// <summary>
        /// Initializes a new instance of the AsyncDataBaseStore class.
        /// </summary>
        public AsyncDataBaseStore()
        {
        }

        #region Settings and Initialization

        /// <summary>
        /// Sets the connection settings using PasswordSettings.
        /// </summary>
        /// <param name="settings">The password settings.</param>
        public virtual void SetSettings(PasswordSettings settings)
        {
            SetSettings((ISettings)settings);
        }

        /// <summary>
        /// Sets the connection settings.
        /// </summary>
        /// <param name="settings">The settings to use.</param>
        public virtual void SetSettings(ISettings settings)
        {
            if (settings is PasswordSettings sets)
            {
                Connector = (DB)SQL.DataBase.GetConnector<DB>(sets);
            }
        }

        /// <summary>
        /// Adds an initialization callback.
        /// </summary>
        /// <param name="onInit">The callback to add.</param>
        public void AddOnInit(InitConnector onInit)
        {
            if (onInit != null && Connector != null)
            {
                Connector.OnInit += onInit;
            }
        }

        /// <summary>
        /// Removes an initialization callback.
        /// </summary>
        /// <param name="onInit">The callback to remove.</param>
        public void RemoveOnInit(InitConnector onInit)
        {
            if (onInit != null && Connector != null)
            {
                Connector.OnInit -= onInit;
            }
        }

        /// <remarks>
        /// TASK-244 — <c>EnterTransactionScope()</c> is entered HERE as well as in every <c>*Core</c>, and
        /// that is what makes the two transaction doors agree. The public CRUD wrapper calls
        /// <c>EnsureInitializedAsync</c> <i>before</i> <c>*Core</c>, so with the per-store door
        /// (<see cref="SetTransactionContext"/>) the boundary was not yet published while schema-ensure ran
        /// and the DDL went onto a connection of its own — committing outside the caller's transaction on
        /// three providers, and on SQLite failing outright with <c>SQLite Error 5: 'database is locked'</c>
        /// once the caller's connection held the write lock (measured). The ambient door
        /// (<c>SqlUnitOfWork</c>) never had that problem, because an ambient travels with the flow rather
        /// than with the store — which is precisely the asymmetry this fixes.
        /// </remarks>
        protected override async Task InitCoreAsync(CancellationToken ct = default)
        {
            // SH-M031 (TASK-170): a store whose SetSettings was never called has no connector, and every operation
            // then answered as if it had worked: a delete or update that wrote nothing, a read of no rows (measured).
            // Init is the funnel every public operation passes through first, so it refuses here.
            if (Connector == null)
                throw new InvalidOperationException(
                    $"{GetType().Name} has no database connector: call SetSettings with the database's settings first.");

            using var _tx = EnterTransactionScope();
            await Task.Run(() => Connector.CreateTable(new[] { typeof(T) }), ct).ConfigureAwait(false);
            if (AsyncConnector != null)
                await AsyncConnector.DoInitAsync(ct);
            else
                await Task.Run(() => Connector.DoInit(), ct);
            // TASK-288 — pin the generation this schema-ensure corresponds to. After CreateTable, so an
            // escape seen while it ran (and therefore already addressed by it) does not read as staleness.
            _initSchemaGeneration = Connector.SchemaGeneration;

            // TASK-290 — ask about durability HERE, while the scope this method entered is still
            // published. See CanRememberInitialization for what went wrong when the base asked it later.
            _initDdlSurvivedRollback = Connector.DdlSurvivesRollback;
        }

        // TASK-290 — whether the DDL of the schema-ensure that just ran was durable, recorded at the one
        // moment the question can be answered correctly.
        //
        // Defaults to true so a store that never enters a boundary — the overwhelming majority — remembers
        // its initialization exactly as before and pays nothing.
        private bool _initDdlSurvivedRollback = true;

        /// <summary>
        /// A schema-ensure that ran inside a caller's transaction boundary is not remembered, because a
        /// rollback would remove the table while the store went on believing it exists (TASK-244).
        /// </summary>
        /// <remarks>
        /// The condition is the connector's, not this store's — see
        /// <c>AbstractConnector.DdlSurvivesRollback</c> — so it stays in step with the provider switch
        /// <c>DoDdlCommand</c> already consults. Measured cost of answering "no": one extra
        /// <c>CREATE TABLE IF NOT EXISTS</c>, on the boundary's own connection, on the next operation. The
        /// cost of the alternative was a store that never schema-ensures again and writes against a table
        /// that is not there — reproduced in
        /// <c>Birko.Data.SQL.SqLite.Tests.SchemaEnsureRollbackResidueTests</c>.
        /// </remarks>
        /// <remarks>
        /// ⚠ <b>TASK-290 — it reads a value captured inside <see cref="InitCoreAsync"/>, and asking the
        /// connector here instead is how this held on one door and not the other.</b> The base evaluates
        /// this <i>after</i> <c>InitCoreAsync</c> has returned, and <c>InitCoreAsync</c> publishes the
        /// per-store transaction context with <c>using var _tx = EnterTransactionScope()</c> — so that
        /// scope is already disposed by the time the base asks. <c>DdlSurvivesRollback</c> then answered
        /// <c>true</c> on the strength of <c>AmbientTransaction == null</c>, and the store remembered an
        /// initialization sitting in a caller's uncommitted transaction. The ambient door
        /// (<c>SqlUnitOfWork</c>) was unaffected only because the caller holds its scope across the whole
        /// operation — precisely the asymmetry TASK-244's own acceptance asked to remove.
        /// <para>
        /// Measured on SQLite with <b>no concurrency at all</b>: through the per-store door a rolled-back
        /// schema-ensure left the table absent and the store initialised, so the next count answered
        /// <c>0</c> with an <b>anomalous</b> schema escape recorded and the next write threw — the exact
        /// signature TASK-290 exists to explain, manufactured on a legitimate path.
        /// </para>
        /// <para>
        /// <b>Not SQLite-specific.</b> The condition is
        /// <c>AmbientTransaction != null &amp;&amp; SupportsTransactionalDdl</c>, which also holds on
        /// PostgreSQL and SQL Server; MySQL is exempt only because its DDL commits itself (TASK-243), and
        /// the captured value says so there too.
        /// </para>
        /// </remarks>
        protected override bool CanRememberInitialization
            => Connector == null || _initDdlSurvivedRollback;

        // TASK-288 — the connector's SchemaGeneration as it stood when this store last schema-ensured.
        //
        // Captured AFTER CreateTable, not before: an escape observed while our own schema-ensure was
        // running has just been addressed by it, and treating that as staleness would re-run forever.
        private long _initSchemaGeneration;

        /// <summary>
        /// A remembered initialization stops being trusted once this connector has seen a table it created
        /// being reported missing.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-288, from consumer Symbio's TASK-627. <c>EnsureSchemaAndReport</c> documented itself, and
        /// TASK-277 justified it, as "rethrow so this attempt is reported, but call <c>DoInit()</c> so the
        /// next attempt can succeed". The second half was not delivered: <c>DoInit()</c> raises an event no
        /// framework code subscribes to and issues no per-entity DDL, so with the table dropped beneath an
        /// initialised store <b>five consecutive writes threw and the table was never recreated</b> — only
        /// a new store instance recovered it. This is the half that makes the promise true, and it is on
        /// the store because the flag that was wrong is the store's.
        /// </para>
        /// <para>
        /// ⚠ <b>Compared, not subscribed.</b> Connectors are cached process-wide per (type, settings id)
        /// while a store is typically per-request, so an event subscription here would accumulate dead
        /// stores on a process-lifetime object — TASK-204's defect. A counter read costs nothing and
        /// cannot leak.
        /// </para>
        /// <para>
        /// ⚠ <b>Gated on the anomaly, not on "a table was missing".</b> The generation only moves for a
        /// table this connector itself created, which is the only case where a store can be initialised
        /// and its table absent. Ordinary lazy first-touch is also a missing table and is roughly 245×
        /// more common per bring-up (measured in Symbio); reacting to it would re-run schema-ensure for
        /// every store on the database, hundreds of times per start-up, for no reason.
        /// </para>
        /// </remarks>
        protected override bool CanTrustRememberedInitialization
            => Connector == null || Connector.SchemaGeneration == _initSchemaGeneration;

        /// <inheritdoc />
        protected override async Task DestroyCoreAsync(CancellationToken ct = default)
        {
            if (Connector == null) return;
            if (AsyncConnector != null)
                await AsyncConnector.DropTableAsync(new[] { typeof(T) }, ct);
            else
                await Task.Run(() => Connector.DropTable(new[] { typeof(T) }), ct);
        }

        #endregion

        #region Core CRUD Operations - Single Item

        protected override async Task<Guid> CreateCoreAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken ct = default)
        {
            if (Connector == null) return Guid.Empty;
            using var _tx = EnterTransactionScope();

            data.EnsureGuid();
            data = StoreDelegates.Apply(processDelegate, data);

            try
            {
                if (AsyncConnector != null)
                    await AsyncConnector.InsertAsync(data, ct);
                else
                    await Task.Run(() => Connector!.Insert(data), ct);
            }
            catch (Exception ex) when (DuplicateCreate.IsDuplicate(Connector, ex))
            {
                // TASK-567: a stored key is refused like every other provider refuses it.
                throw DuplicateCreate.Refusal(typeof(T), ex);
            }
            return data.Guid!.Value;
        }

        protected override async Task<T?> ReadCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            if (Connector == null) return default;
            using var _tx = EnterTransactionScope();

            if (AsyncConnector != null)
            {
                await foreach (var item in AsyncConnector.SelectAsync(typeof(T), filter as LambdaExpression, null, 1, null, ct))
                {
                    if (item is T typed) return typed;
                }
                return default;
            }

            var results = await Task.Run(() => Connector.Select(typeof(T), filter as LambdaExpression), ct);
            if (results == null) return default;

            foreach (var item in results)
            {
                if (item is T typedItem)
                {
                    return typedItem;
                }
            }
            return default;
        }

        /// <summary>
        /// TASK-632: the connector's classifier, so an update colliding with a unique index is translated by the public
        /// update into <see cref="Birko.Data.Exceptions.StoreUniqueViolationException"/>, as a create already is.
        /// </summary>
        protected override bool IsDuplicateKeyException(Exception ex) => DuplicateCreate.IsDuplicate(Connector, ex);

        protected override async Task UpdateCoreAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken ct = default)
        {
            if (Connector == null) return;
            using var _tx = EnterTransactionScope();

            var conditions = new List<SQL.Conditions.Condition>();

            foreach (var field in SQL.DataBase.GetPrimaryFields(typeof(T)))
            {
                conditions.Add(SQL.DataBase.CreateCondition(field, data));
            }

            data = StoreDelegates.Apply(processDelegate, data);

            var matched = AsyncConnector != null
                ? await AsyncConnector.UpdateAsync(data, conditions, ct)
                : await Task.Run(() => Connector!.Update(data, conditions), ct);
            // SH-M306 (TASK-555): a statement that matched no row means the entity is not stored — say so.
            if (matched == 0)
            {
                throw new EntityNotFoundException(typeof(T), data.Guid);
            }
        }

        /// <summary>
        /// TASK-1013 — a compare-and-set on one row: reads it by id, and when <paramref name="condition"/> holds applies
        /// <paramref name="update"/> and writes it with <c>UPDATE … WHERE Guid = @g AND &lt;condition&gt;</c>. The entity is
        /// returned only when that statement matched exactly one row, so of concurrent claims exactly one wins: every
        /// provider re-evaluates the WHERE on the row as it stands once it holds the row's write lock.
        /// </summary>
        /// <remarks>
        /// Allowed inside a transaction (<see cref="SetTransactionContext"/> or an ambient <c>SqlUnitOfWork</c>): the
        /// statement runs on the transaction's connection and its matched-row count is known at once, and the row lock it
        /// takes is held to the end of the transaction, so a competing claim waits and then matches nothing (or, under a
        /// stricter isolation level, is refused by the server — never a second winner). A rollback undoes the claim with
        /// the rest of the transaction.
        /// <para>
        /// The condition is translated to SQL before anything is read; a condition the translator cannot express is
        /// refused, never evaluated in memory instead.
        /// </para>
        /// </remarks>
        /// <inheritdoc cref="IAsyncConditionalUpdateStore{T}.UpdateIfAsync"/>
        public async Task<T?> UpdateIfAsync(Guid guid, Expression<Func<T, bool>> condition, Action<T> update, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(condition);
            ArgumentNullException.ThrowIfNull(update);
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (Connector == null || guid == Guid.Empty) return null;

            Expression<Func<T, bool>> byId = x => x.Guid == guid;
            var conditions = SQL.DataBase.ParseConditionExpression(
                Birko.Data.Expressions.ExpressionParameterReplacer.AndAlso(byId, condition)).ToList();

            var item = await ReadCoreAsync(byId, ct).ConfigureAwait(false);
            if (item == null || !condition.Compile()(item)) return null;
            update(item);
            if (item.Guid != guid)
                throw new InvalidOperationException($"UpdateIfAsync's update changed the id of {typeof(T).Name} {guid}; an update must not change it.");

            using var _tx = EnterTransactionScope();
            var matched = AsyncConnector != null
                ? await AsyncConnector.UpdateAsync(typeof(T), item, conditions, ct).ConfigureAwait(false)
                : await Task.Run(() => Connector!.Update(typeof(T), item, conditions), ct).ConfigureAwait(false);
            return matched == 1 ? item : null;
        }

        protected override async Task DeleteCoreAsync(T data, CancellationToken ct = default)
        {
            if (Connector == null || data == null) return;
            using var _tx = EnterTransactionScope();

            var conditions = new List<SQL.Conditions.Condition>();
            foreach (var field in SQL.DataBase.GetPrimaryFields(typeof(T)))
            {
                conditions.Add(SQL.DataBase.CreateCondition(field, data));
            }

            if (AsyncConnector != null)
                await AsyncConnector.DeleteAsync(typeof(T), conditions, ct);
            else
                await Task.Run(() => Connector!.Delete(typeof(T), conditions), ct);
        }

        #endregion

        #region Query and Count Operations

        protected override async Task<long> CountCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            if (Connector == null) return 0;
            using var _tx = EnterTransactionScope();

            if (AsyncConnector != null)
                return await AsyncConnector.SelectCountAsync(typeof(T), filter, ct);
            return await Task.Run(() => Connector!.SelectCount(typeof(T), filter), ct);
        }

        #endregion
    }
}
