using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Connectors.Strategies;
using PasswordSettings = Birko.Configuration.PasswordSettings;

namespace Birko.Data.SQL.Connectors
{
    /// <summary>
    /// Base class for SQL database connectors containing shared functionality.
    /// </summary>
    public abstract partial class AbstractConnectorBase
    {
        protected readonly PasswordSettings _settings = null!;
        protected readonly object _lock = new();
        /// <summary>
        /// Whether <c>DoInit</c> is running <b>on this call flow</b>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-270. This was <c>{ get; protected set; }</c> — a plain mutable flag on an object
        /// <see cref="DataBase.GetConnector"/> caches <b>process-wide</b> per (type, settings id), which
        /// made it the fourth instance of the pattern that task exists to close, and the worst-behaved:
        /// re-entrancy is a property of <i>one call flow</i>, and this published it to every concurrent
        /// caller of the same database.
        /// </para>
        /// <para>
        /// ⚠ <b>The failure was a silent skip, not a race on a bit.</b> <c>DoInit</c> reads the flag and
        /// returns when it is set, so while thread A was inside its <c>OnInit</c> handlers, thread B
        /// calling <c>DoInit()</c> had its initialisation <b>discarded</b> — not deferred, not retried —
        /// and carried on believing it had run. The unsynchronised check-then-set is the smaller half.
        /// </para>
        /// <para>
        /// An <see cref="AsyncLocal{T}"/> per instance is flow-scoped <i>and</i> instance-scoped, so a
        /// handler that re-enters this connector still short-circuits (which is what the guard is for)
        /// while a different flow, or a different connector in the same flow, is unaffected. Same
        /// reasoning and same mechanism as <c>AmbientSqlTransaction</c>, which TASK-240 introduced to move
        /// the *transaction* off this same shared object.
        /// </para>
        /// <para>
        /// The setter is gone rather than narrowed: measured at TASK-270, nothing outside
        /// <c>AbstractConnector.DoInit</c> ever wrote it, and no consumer reads it.
        /// </para>
        /// </remarks>
        public bool IsInitializing => _isInitializing.Value;

        private readonly System.Threading.AsyncLocal<bool> _isInitializing = new();

        /// <summary>
        /// Marks the current call flow as initialising for the duration of the returned scope.
        /// </summary>
        protected IDisposable EnterInitializingScope()
        {
            _isInitializing.Value = true;
            return new InitializingScope(this);
        }

        private sealed class InitializingScope : IDisposable
        {
            private readonly AbstractConnectorBase _owner;
            public InitializingScope(AbstractConnectorBase owner) => _owner = owner;
            public void Dispose() => _owner._isInitializing.Value = false;
        }

        /// <summary>
        /// Gets the connection settings for this connector.
        /// </summary>
        public PasswordSettings Settings => _settings;

        /// <summary>
        /// Retry policy for a statement the server guarantees it did not apply. Default
        /// <see cref="DefaultRetryPolicy"/>: two retries, 50 ms then 100 ms, with jitter. Set
        /// <see cref="RetryPolicy.None"/> to turn retrying off.
        /// </summary>
        /// <remarks>
        /// TASK-305 (the user's decision, 2026-11-04, narrowed with the user 2026-11-05). It was <c>None</c>, so a
        /// SQL Server deadlock victim — an error that says "Rerun the transaction" — failed the write. A retry is
        /// made only when re-running cannot apply the write twice: the failure came before the statement was sent
        /// (the connection would not open), or <see cref="IsNotAppliedException"/> says the server rolled it back
        /// (a deadlock victim, a serialization failure, a lock wait, SQLite busy). A command timeout or a
        /// connection lost mid-statement is transient but is NOT retried: the write may have been applied.
        /// A write inside a caller's transaction is never retried (TASK-242).
        /// </remarks>
        public RetryPolicy RetryPolicy { get; set; } = DefaultRetryPolicy();

        /// <summary>The policy a connector starts with: 2 retries, 50 ms then 100 ms (±25% jitter), at most 500 ms.</summary>
        /// <remarks>A new instance per call: a policy is mutable, and one shared instance would let a connector's
        /// change reach every other connector (rule 36).</remarks>
        public static RetryPolicy DefaultRetryPolicy() => new()
        {
            MaxRetries = 2,
            BaseDelay = TimeSpan.FromMilliseconds(50),
            MaxDelay = TimeSpan.FromMilliseconds(500),
            UseExponentialBackoff = true,
            BackoffMultiplier = 2.0,
            AddJitter = true,
        };

        /// <summary>
        /// Whether this provider's DDL can run inside a transaction without ending it. True for every
        /// provider that has transactional DDL; <b>false for MySQL and MariaDB</b>, which implicitly
        /// commit an open transaction on any DDL statement.
        /// </summary>
        /// <remarks>
        /// A provider capability in the same family as <see cref="IsTransientException"/> and
        /// <see cref="IsMissingTableException"/>: stated once, consulted by the one place that needs it
        /// (<c>AbstractConnector.DoDdlCommand</c>), never re-derived per call site.
        /// <para>
        /// <b>Why it exists.</b> Stores initialise lazily, so a store's first data access issues
        /// <c>CREATE TABLE IF NOT EXISTS</c> — and after TASK-240 that DDL runs on the ambient boundary's
        /// connection. On MySQL that silently committed the caller's transaction before their own write
        /// even ran, so the later rollback undid nothing (TASK-243). Where this is false, DDL is
        /// deliberately issued <i>off</i> the boundary instead.
        /// </para>
        /// <para>
        /// The two halves of the trade land on opposite providers, which is what makes the switch safe:
        /// SQLite <b>needs</b> DDL on the boundary's connection (a second connection cannot take the write
        /// lock the boundary holds and blocks for the whole busy timeout), and MySQL needs it off. Measured
        /// on MySQL 8.4: an open transaction holding a row lock on a table does <b>not</b> block a
        /// concurrent <c>CREATE TABLE IF NOT EXISTS</c> on that same table (17 ms), so the second
        /// connection this implies is not a metadata-lock hazard.
        /// </para>
        /// </remarks>
        public virtual bool SupportsTransactionalDdl => true;

        /// <summary>
        /// The most parameters one command may bind on this provider (TASK-833). A statement whose <c>IN</c> list would take
        /// it past this is split into chunks by <see cref="InListChunkPlanner"/>, or refused where it cannot be split. The
        /// base answers "no limit"; each provider names its own.
        /// </summary>
        public virtual int MaxCommandParameters => int.MaxValue;

        /// <summary>
        /// The <c>IN</c> list length past which a list that can be split is run in chunks of this size, to keep each
        /// statement's binding and rendering cost bounded (TASK-833). 1000 on every provider (the user's decision).
        /// </summary>
        public virtual int PreferredInListChunkSize => 1000;

        /// <summary>
        /// TASK-833. Plans one statement's <c>IN</c> chunking. <paramref name="build"/> builds the statement on a command for
        /// a given condition list; when the lists are longer than <see cref="PreferredInListChunkSize"/> it is run once, on
        /// a command of a connection that is never opened, with the split list cut to one value, and the parameter count
        /// it leaves is the statement's overhead (tenant, soft delete, SET values, limit). Callers throw the refusal before
        /// <c>DoCommand</c>, whose exception path re-wraps it.
        /// </summary>
        protected InListChunkPlan PlanInListChunks(
            string operation,
            IReadOnlyList<Conditions.Condition>? conditions,
            Action<DbCommand, IReadOnlyList<Conditions.Condition>> build,
            string? statementReason = null,
            IDictionary<int, string>? updateFields = null,
            bool isExpressionValues = false)
        {
            // TASK-849: an update's written columns come from its own field list, never from its rendered SQL.
            var written = updateFields == null ? null : SetClauses.WrittenBy(updateFields, isExpressionValues);
            return InListChunkPlanner.Plan(operation, conditions, MaxCommandParameters, PreferredInListChunkSize, probe =>
            {
                using var connection = CreateConnection(_settings);
                using var command = connection.CreateCommand();
                build(command, probe);
                return command.Parameters.Count;
            }, statementReason, written, writtenColumnsUnknown: updateFields != null && written == null);
        }

        /// <summary>The statement-level reason a read cannot be chunked, or null (TASK-833).</summary>
        protected static string? SortOrPageReason(IDictionary<string, bool>? orderFields, int? limit, int? offset)
        {
            if (orderFields != null && orderFields.Count > 0) return "the read is sorted, and a sort across chunks is not the database's sort";
            if (limit != null || offset != null) return "the read is paged (limit / offset), and a page across chunks is not the database's page";
            return null;
        }

        /// <summary>
        /// Whether <paramref name="field"/>'s <c>PRIMARY KEY</c> is emitted. True for every key on every provider except
        /// where a provider must leave an <b>implicit</b> key out (<c>AbstractField.IsImplicitPrimary</c>, TASK-567):
        /// TimescaleDB, whose hypertables refuse a key without the time column. The drift check asks the same question,
        /// so a key left out on purpose is never reported as missing.
        /// </summary>
        public virtual bool EmitsPrimaryKey(Fields.AbstractField field) => field.IsPrimary;

        /// <summary>
        /// Whether this provider case-folds an identifier that was emitted <b>unquoted</b>. True for
        /// PostgreSQL (and therefore TimescaleDB), which folds to lower case; false for SQLite, MySQL and
        /// MSSql, which preserve the spelling they were given.
        /// </summary>
        /// <remarks>
        /// A provider capability in the same family as <see cref="SupportsTransactionalDdl"/> and
        /// <see cref="IsMissingTableException"/>: stated once, consulted by the one producer that needs it
        /// (<see cref="CatalogueNameLiteral"/>), never re-derived per call site.
        /// <para>
        /// <b>Why the framework has to know.</b> <c>AbstractConnector.CreateTable</c> quotes the table name
        /// and emits column definitions <b>bare</b> (§ Conventions, TASK-209), so on a folding provider the
        /// stored column name is folded while the table keeps its spelling. Everywhere an identifier is
        /// emitted <i>as an identifier</i> that asymmetry takes care of itself — the parser folds the
        /// reference the same way it folded the definition. It only becomes visible where a name travels as
        /// a string <b>value</b> instead, because the parser never sees an identifier there and never folds
        /// it: the name has to arrive already folded or it will not match <c>pg_attribute.attname</c>.
        /// </para>
        /// <para>
        /// Consequence worth stating: a table whose column was created <i>quoted</i> and mixed-case is not
        /// addressable through <see cref="CatalogueNameLiteral"/>. That is deliberate — this framework never
        /// quotes a column definition, so it cannot produce such a table.
        /// </para>
        /// </remarks>
        public virtual bool FoldsUnquotedIdentifiers => false;

        /// <summary>
        /// Whether a database holds schemas, so an entity's schema is a qualifier (<c>"reporting"."evts"</c>) rather than a
        /// <c>schema__</c> prefix of the table name (TASK-272). PostgreSQL, TimescaleDB and SQL Server do; MySQL (where a
        /// schema IS a database) and SQLite do not.
        /// </summary>
        public virtual bool SupportsSchemas => false;

        /// <summary>The connection-wide default schema from the settings (<c>ISqlSchemaSettings.Schema</c>), or null.</summary>
        public string? DefaultSchema { get; }

        /// <summary>
        /// The physical relation a LOGICAL table name stands for on this connection: its schema (null for the connection's
        /// own default) and its stored name (TASK-272).
        /// </summary>
        /// <remarks>
        /// The schema is the entity's own (<c>DataBase.TableSchema</c>), else <see cref="DefaultSchema"/>. Where
        /// <see cref="SupportsSchemas"/> is false it becomes the name's prefix, <c>schema__name</c>, the user's decision:
        /// a MySQL schema is another database, so honouring it as a qualifier would silently cross databases.
        /// </remarks>
        public (string? Schema, string Name) PhysicalTable(string table)
        {
            if (string.IsNullOrEmpty(table))
            {
                return (null, table);
            }
            var schema = DataBase.TableSchema(table) ?? DefaultSchema;
            if (schema == null)
            {
                return (null, table);
            }
            return SupportsSchemas ? (schema, table) : (null, DataBase.PrefixedTableName(schema, table));
        }

        /// <summary>
        /// The quoted relation for a LOGICAL table name: <c>"evts"</c>, <c>"reporting"."evts"</c> or <c>`reporting__evts`</c>.
        /// The one producer every statement naming a table goes through (TASK-272). Without a schema it is exactly
        /// <see cref="QuoteIdentifier"/>, so a model without one renders as it always did.
        /// </summary>
        public string TableIdentifier(string table)
        {
            var (schema, name) = PhysicalTable(table);
            return schema == null ? QuoteIdentifier(name) : QuoteIdentifier(schema) + "." + QuoteIdentifier(name);
        }

        /// <summary>
        /// The value a <see cref="TableExistsSql"/> query binds as <c>@tableName</c> for a LOGICAL table name: the stored
        /// name here, and the rendered relation where the query resolves it as one (PostgreSQL, SQL Server) (TASK-272).
        /// </summary>
        public virtual object TableExistsArgument(string table) => PhysicalTable(table).Name;

        /// <summary>
        /// A string literal's content naming the relation for <paramref name="table"/> in a catalogue function
        /// (<c>::regclass</c>, <c>to_regclass</c>, <c>OBJECT_ID</c>), already escaped for the surrounding quotes (TASK-272).
        /// </summary>
        /// <remarks>
        /// A caller-supplied qualified name (<c>reporting.evts</c>) keeps <see cref="QualifiedIdentifier"/>'s per-part
        /// quoting (TASK-262); a logical table name renders through <see cref="TableIdentifier"/>, schema included.
        /// </remarks>
        public string RelationLiteral(string table)
            => SqlLiteral.EscapeLiteral(HasUnquotedDot(table) ? QualifiedIdentifier(table) : TableIdentifier(table));

        private bool HasUnquotedDot(string name)
        {
            var open = IdentifierQuoteOpen;
            var close = IdentifierQuoteClose;
            var quoted = false;
            foreach (var c in name ?? string.Empty)
            {
                if (!quoted && c == open) quoted = true;
                else if (quoted && c == close) quoted = false;
                else if (!quoted && c == '.') return true;
            }
            return false;
        }

        /// <summary>
        /// The statement creating <paramref name="schema"/> if it is missing, or null where a schema is not a container
        /// this connector creates (TASK-272). Run before a table is created in it.
        /// </summary>
        protected virtual string? EnsureSchemaSql(string schema) => null;

        /// <summary>The <see cref="EnsureSchemaSql"/> statement for <paramref name="table"/>'s schema, or null.</summary>
        protected string? EnsureSchemaSqlFor(string table)
        {
            var (schema, _) = PhysicalTable(table);
            return schema == null ? null : EnsureSchemaSql(schema);
        }

        /// <summary>
        /// Determines whether an exception is transient and the operation should be retried.
        /// Override in provider-specific connectors to detect provider-specific transient errors
        /// (e.g., SQL Server error 1205 for deadlocks, PostgreSQL 40P01, MySQL 1213).
        /// </summary>
        public virtual bool IsTransientException(Exception ex)
        {
            if (ex is TimeoutException) return true;
            if (ex is DbException dbEx && dbEx.IsTransient) return true;
            return false;
        }

        /// <summary>
        /// Whether the server guarantees the failed statement or transaction applied <b>nothing</b>, so running it
        /// again cannot apply it twice: a deadlock victim, a serialization failure, a lock wait that gave up, SQLite
        /// busy. Narrower than <see cref="IsTransientException"/>, which also covers a command timeout and a lost
        /// connection — failures that can arrive after the server applied the write.
        /// </summary>
        /// <remarks>
        /// TASK-305: the only errors the retry acts on once a statement has been sent. Base: none, so a provider
        /// that does not say retries nothing after sending. Like <see cref="IsTransientException"/> it tests the
        /// exception itself, not its inner chain.
        /// </remarks>
        public virtual bool IsNotAppliedException(Exception ex) => false;

        /// <summary>
        /// Whether a not-applied lock error arrived only after the provider had already waited for the lock as long as it
        /// allows, so retrying it would repeat that whole wait (TASK-938). Base: never.
        /// </summary>
        /// <remarks>
        /// SQLite: Microsoft.Data.Sqlite loops on SQLITE_BUSY / SQLITE_LOCKED inside the command until the command timeout,
        /// so a busy error after the full timeout is the end of a wait, not the start of one. Retrying it made one blocked
        /// write wait (MaxRetries + 1) x the timeout: 90 s at the 30 s default (measured by Symbio, TASK-1101).
        /// </remarks>
        public virtual bool WaitedOutLockTimeout(Exception ex, TimeSpan elapsed) => false;

        /// <summary>
        /// Determines whether an exception indicates the queried table/relation does not exist, so a
        /// reader can yield an empty result instead of faulting. The base match is SQLite's wording
        /// ("no such table"); provider-specific connectors override this to add their own phrasing
        /// (PostgreSQL: 'relation "x" does not exist', MySQL: "doesn't exist", MSSQL: "Invalid object name").
        /// Mirrors the <see cref="IsTransientException"/> override pattern.
        /// </summary>
        public virtual bool IsMissingTableException(Exception ex)
        {
            return ex.Message.Contains("no such table", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// <see cref="IsMissingTableException"/> applied to an exception <b>and every inner exception</b>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-285. The direct predicate tests <c>ex.Message</c> only, which is right where it is used —
        /// the reader catches the provider's own exception, unwrapped. Anything downstream of
        /// <c>InitException</c> does not get that: <c>AbstractConnector.EnsureSchemaAndReport</c> rethrows
        /// as <c>new Exception(commandText, ex)</c>, so the outer message is the <b>SQL text</b> and the
        /// provider's "no such table" is one level down.
        /// </para>
        /// <para>
        /// ⚠ <b>A caller that used the direct predicate there would compile, run, and silently never
        /// match</b> — the fix would look applied while changing nothing. That is the whole reason this
        /// exists as its own named member rather than as an inline <c>ex.InnerException</c> check at one
        /// call site.
        /// </para>
        /// <para>
        /// It calls the <b>virtual</b> predicate at every level, so each provider's phrasing keeps working
        /// through its override — PostgreSQL's <c>relation "x" does not exist</c>, MySQL's
        /// <c>doesn't exist</c>, MSSQL's <c>Invalid object name</c>.
        /// </para>
        /// </remarks>
        public bool IsMissingTableExceptionChain(Exception? ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (IsMissingTableException(current))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The name of the table <paramref name="ex"/> says is missing, or null when this provider's
        /// wording cannot be parsed.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-293. <c>AbstractConnector</c> decides whether an escape is <b>the anomaly</b> — a table
        /// this connector created being reported missing — and before this it asked the question of the
        /// <i>statement</i>: does any recorded table name occur as a substring of the SQL? That is the
        /// wrong question twice over, and both were measured:
        /// </para>
        /// <list type="bullet">
        /// <item>a recorded <c>Movement</c> makes a first touch of <c>StockMovements</c> read as the
        /// anomaly, because the shorter name sits inside the longer one;</item>
        /// <item>with no name collision at all, a statement naming two tables — one created, one not —
        /// reads as the anomaly on the strength of the created one, which is simply the shape a view or a
        /// multi-type count produces.</item>
        /// </list>
        /// <para>
        /// The provider's own error names the table that is actually missing, and names only that one, so
        /// the discriminator can be exact. Measured on SQLite:
        /// <c>SELECT count(*) FROM "Ledger", "StockMovements"</c> raises
        /// <c>no such table: StockMovements</c> — the missing one, and <b>not</b> <c>Ledger</c>.
        /// </para>
        /// <para>
        /// ⚠ <b>Extract around the QUOTES, not around the English.</b> PostgreSQL and MySQL localise the
        /// prose in these messages but never the identifier, so a phrase-anchored parse would silently
        /// stop matching on a server whose <c>lc_messages</c> is not English — and a silent non-match here
        /// disables TASK-288's healing rather than announcing anything. Same reasoning
        /// <see cref="IsMissingTableException"/> records for keying PostgreSQL on the SQLSTATE.
        /// </para>
        /// <para>
        /// The base implementation is SQLite's wording, matching <see cref="IsMissingTableException"/>.
        /// </para>
        /// </remarks>
        public virtual string? MissingTableName(Exception ex)
        {
            // SQLite: "SQLite Error 1: 'no such table: Widgets'." and, for an explicit database prefix,
            // "no such table: main.Widgets".
            const string marker = "no such table:";
            var at = ex.Message?.IndexOf(marker, StringComparison.OrdinalIgnoreCase) ?? -1;
            return at < 0 ? null : TrimTableName(ex.Message!.Substring(at + marker.Length));
        }

        /// <summary>
        /// <see cref="MissingTableName"/> applied to an exception <b>and every inner exception</b> — the
        /// shape <see cref="IsMissingTableExceptionChain"/> already has, and for the same reason:
        /// <c>InitException</c> rewraps, so the provider's own message is not the outermost one.
        /// </summary>
        public string? MissingTableNameChain(Exception? ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                var name = MissingTableName(current);
                if (!string.IsNullOrEmpty(name))
                {
                    return name;
                }
            }
            return null;
        }

        /// <summary>
        /// Cleans one extracted identifier: strips the trailing punctuation each provider's wording adds,
        /// any quoting, and a schema or database qualifier.
        /// </summary>
        /// <remarks>
        /// The qualifier goes because <c>AbstractConnector.TablesCreated</c> is keyed by the bare
        /// <c>Table.Name</c> the framework created, never by a qualified one — so keeping
        /// <c>mydb.Widgets</c> would fail to match the very entry it is looking for.
        /// </remarks>
        protected static string? TrimTableName(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }
            var name = raw.Trim().TrimEnd('.', '\'', '"', ')', ';', ',');
            name = name.Trim().Trim('\'', '"', '`', '[', ']');
            var dot = name.LastIndexOf('.');
            if (dot >= 0 && dot < name.Length - 1)
            {
                name = name.Substring(dot + 1);
            }
            name = name.Trim().Trim('\'', '"', '`', '[', ']');
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        /// <summary>
        /// The first single- or double-quoted token in <paramref name="message"/>, cleaned — the shape
        /// PostgreSQL (<c>relation "x" does not exist</c>), MySQL (<c>Table 'db.x' doesn't exist</c>) and
        /// SQL Server (<c>Invalid object name 'dbo.X'.</c>) all use.
        /// </summary>
        protected static string? FirstQuotedToken(string? message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return null;
            }
            foreach (var quote in new[] { '"', '\'' })
            {
                var open = message!.IndexOf(quote);
                if (open < 0) continue;
                var close = message.IndexOf(quote, open + 1);
                if (close > open + 1)
                {
                    return TrimTableName(message.Substring(open + 1, close - open - 1));
                }
            }
            return null;
        }

        /// <summary>
        /// One attempt of a retried action. The action calls <see cref="MarkSent"/> once its connection is open,
        /// just before it sends anything; until then a transient failure cannot have applied anything.
        /// </summary>
        protected sealed class RetryAttempt
        {
            /// <summary>Whether a statement may have reached the server in this attempt.</summary>
            public bool Sent { get; private set; }

            /// <summary>From here on, only an <see cref="IsNotAppliedException"/> failure is retried.</summary>
            public void MarkSent() => Sent = true;
        }

        /// <summary>
        /// Whether a failed attempt may run again: a transient failure, and either nothing was sent yet or the
        /// server says it applied nothing (TASK-305), unless the provider already waited out its lock timeout (TASK-938).
        /// </summary>
        private bool MayRetry(Exception ex, RetryAttempt attempt, TimeSpan elapsed)
            => IsTransientException(ex) && (!attempt.Sent || IsNotAppliedException(ex)) && !WaitedOutLockTimeout(ex, elapsed);

        /// <summary>
        /// Runs <paramref name="action"/>, and again under <see cref="RetryPolicy"/> when it failed in a way
        /// <see cref="MayRetry"/> allows. Each attempt gets a fresh <see cref="RetryAttempt"/>.
        /// </summary>
        protected void ExecuteWithRetry(Action<RetryAttempt> action, string? commandText = null)
        {
            var policy = RetryPolicy;
            for (int attempt = 0; ; attempt++)
            {
                var state = new RetryAttempt();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    action(state);
                    return;
                }
                catch (Exception ex) when (attempt < policy.MaxRetries && MayRetry(ex, state, clock.Elapsed))
                {
                    var delay = policy.GetDelay(attempt + 1);
                    Thread.Sleep(delay);
                }
            }
        }

        /// <summary>The async twin of <see cref="ExecuteWithRetry"/>.</summary>
        protected async Task ExecuteWithRetryAsync(Func<RetryAttempt, Task> action, CancellationToken ct = default, string? commandText = null)
        {
            var policy = RetryPolicy;
            for (int attempt = 0; ; attempt++)
            {
                var state = new RetryAttempt();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    await action(state).ConfigureAwait(false);
                    return;
                }
                catch (Exception ex) when (attempt < policy.MaxRetries && MayRetry(ex, state, clock.Elapsed))
                {
                    var delay = policy.GetDelay(attempt + 1);
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                }
            }
        }

        // Strategy pattern for condition building — keyed by ConditionType for O(1) dispatch
        private readonly Dictionary<Conditions.ConditionType, IConditionStrategy> _conditionStrategyMap = new();

        protected AbstractConnectorBase(PasswordSettings settings)
        {
            _settings = settings;
            DefaultSchema = settings is Stores.ISqlSchemaSettings { Schema: { Length: > 0 } schema }
                ? DataBase.ValidateSchemaName(schema)
                : null;
            InitializeConditionStrategies();
        }

        /// <summary>
        /// Initializes the condition strategy builders
        /// </summary>
        private void InitializeConditionStrategies()
        {
            IConditionStrategy[] strategies =
            [
                new Strategies.EqualConditionStrategy(),
                new Strategies.ComparisonConditionStrategy(),
                new Strategies.LikeConditionStrategy(),
                new Strategies.InConditionStrategy(),
                new Strategies.NullConditionStrategy(),
            ];
            foreach (var strategy in strategies)
                foreach (Conditions.ConditionType ct in Enum.GetValues<Conditions.ConditionType>())
                    if (strategy.CanHandle(ct))
                        _conditionStrategyMap[ct] = strategy;
        }

        /// <summary>
        /// Creates a database connection.
        /// </summary>
        public abstract DbConnection CreateConnection(PasswordSettings settings);

        /// <summary>
        /// TASK-942: an unopened connection that reads the schema from the database afresh, for one retry of a read that
        /// met a missing table outside a transaction. Null, the default, for a provider whose missing table is never a
        /// stale view of the schema (the server-side catalogues: TASK-296 measured PostgreSQL clean).
        /// </summary>
        public virtual DbConnection? CreateSchemaFreshConnection(PasswordSettings settings) => null;

        /// <summary>
        /// Converts a DbType to database-specific type string.
        /// </summary>
        public abstract string ConvertType(DbType type, Fields.AbstractField field);

        /// <summary>Precision a decimal column gets when the model declares none (TASK-512).</summary>
        /// <remarks>Equal to <c>Birko.Models.ValueData.StoreDecimalPrecision</c>, the pair every framework mapping uses; a test pins the two together.</remarks>
        public const int DefaultDecimalPrecision = 22;

        /// <summary>Scale a decimal column gets when the model declares none (TASK-512).</summary>
        public const int DefaultDecimalScale = 6;

        /// <summary>
        /// <c>DECIMAL(p,s)</c> for <paramref name="field"/>, with the canonical default standing in for whichever
        /// half the model did not declare. For providers where a bare <c>DECIMAL</c> means scale 0.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-512. A bare <c>DECIMAL</c> is <c>decimal(10,0)</c> on MySQL and <c>DECIMAL(18,0)</c> on SQL Server,
        /// so an unprecisioned <c>decimal</c> property stored <c>7.5</c> as <c>8</c> — measured on 8.4 and 2022, no
        /// error. <c>ConvertType</c> previously emitted the bare form unless BOTH halves were declared, so a lone
        /// <c>[PrecisionField]</c> was silently ignored as well (rule 55).
        /// </para>
        /// <para>
        /// Not used by PostgreSQL (a bare <c>NUMERIC</c> is unbounded and lossless) or SQLite (exact
        /// <c>TEXT COLLATE BIRKO_DECIMAL</c> since TASK-513): bounding them would add a ceiling and a drift report to
        /// columns that lose nothing.
        /// </para>
        /// </remarks>
        /// <exception cref="Exceptions.FieldAttributeException">The resulting scale exceeds the precision.</exception>
        protected static string BoundedDecimalType(Fields.AbstractField? field)
        {
            var decimalField = field as Fields.DecimalField;
            var precision = decimalField?.Precision ?? DefaultDecimalPrecision;
            var scale = decimalField?.Scale ?? DefaultDecimalScale;
            if (scale > precision)
            {
                throw new Exceptions.FieldAttributeException(
                    $"{field?.Property?.DeclaringType?.FullName}.{field?.Name}: a decimal column of precision {precision} "
                    + $"cannot have scale {scale}. Declare both [PrecisionField] and [ScaleField] (or HasPrecision(..).HasScale(..)).");
            }
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "DECIMAL({0},{1})", precision, scale);
        }

        /// <summary>
        /// Gets the field definition string for a specific field.
        /// </summary>
        public abstract string FieldDefinition(Fields.AbstractField field);

        /// <summary>
        /// The keyword between <c>ALTER TABLE t</c> and a column definition. <c>ADD COLUMN</c> everywhere
        /// except SQL Server, whose grammar has no <c>COLUMN</c> there.
        /// </summary>
        /// <remarks>
        /// TASK-510. Hard-coded as <c>ADD COLUMN</c> until then, so <c>AlterTableAdd</c> — and through it the
        /// migrations' <c>AddColumn</c> — had never worked on SQL Server: measured on 2022 as
        /// <c>Msg 156, Incorrect syntax near the keyword 'COLUMN'</c>.
        /// </remarks>
        public virtual string AddColumnClause => "ADD COLUMN";

        /// <summary>
        /// The statement that renames column <paramref name="from"/> of <paramref name="table"/> to <paramref name="to"/>,
        /// keeping its values. Both names are quoted, so a column reachable only under its exact stored case is reached.
        /// </summary>
        /// <remarks>TASK-633. <c>RENAME COLUMN</c> is PostgreSQL's, SQLite's (3.25+) and MySQL's (8.0+); SQL Server
        /// renames through <c>sp_rename</c> and overrides this.</remarks>
        /// <summary>
        /// What a connection must provide before it can run <paramref name="sql"/>, which this connector produced; null when
        /// any connection to the database can. TASK-633: a repair plan's statements are run by the consumer, often on a
        /// connection the framework never opened, so a requirement is announced with them rather than discovered (rule 64).
        /// </summary>
        public virtual string? StatementRequirement(string sql) => null;

        public virtual string RenameColumnSql(string table, string from, string to)
            => RenameColumnSql(table, from, to, quoteColumns: true);

        /// <summary>
        /// <see cref="RenameColumnSql(string, string, string)"/> with the columns quoted (a repair renaming to an exact,
        /// case-sensitive name) or bare (a migration renaming a model-created column; TASK-637). Bare names must already be
        /// validated identifiers.
        /// </summary>
        public virtual string RenameColumnSql(string table, string from, string to, bool quoteColumns)
            => "ALTER TABLE " + TableIdentifier(table) + " RENAME COLUMN " + Column(from, quoteColumns) + " TO " + Column(to, quoteColumns);

        /// <summary>A column, quoted or bare.</summary>
        protected string Column(string name, bool quoted) => quoted ? QuoteIdentifier(name) : name;

        /// <summary>
        /// The right-hand side of <c>column = …</c> for a <c>PropertyUpdate</c> increment. By default
        /// <c>column + parameter</c>, the native addition, exact wherever the column's type is.
        /// </summary>
        /// <remarks>
        /// TASK-513. SQLite overrides it for a <c>decimal</c> column, whose native <c>+</c> goes through a double.
        /// </remarks>
        /// <summary>
        /// TASK-515: <paramref name="stored"/> (a field's stored form, <see cref="Fields.AbstractField.ToStoredValue"/>) as this
        /// provider stores it in <paramref name="field"/>'s column; unchanged where the server applies the column's declaration
        /// itself. SQLite fits a declared decimal (<c>SqLiteDecimal.Fit</c>).
        /// </summary>
        public virtual object? FitStoredValue(Fields.AbstractField field, object? stored) => stored;

        /// <summary>TASK-515: <paramref name="sql"/>, a value computed in SQL for <paramref name="field"/>'s column, as this provider
        /// stores it; unchanged where the server applies the column's declaration itself.</summary>
        public virtual string FitStoredExpression(Fields.AbstractField field, string sql) => sql;

        /// <summary>TASK-515: <paramref name="values"/> (column name → stored value) through <see cref="FitStoredValue"/>.</summary>
        internal Dictionary<string, object> FitStoredValues(IEnumerable<Fields.AbstractField> fields, Dictionary<string, object> values)
        {
            foreach (var field in fields)
            {
                if (field != null && values.TryGetValue(field.Name, out var value))
                    values[field.Name] = FitStoredValue(field, value)!;
            }
            return values;
        }

        /// <summary>
        /// TASK-1150 / TASK-1158 (the user's decision, 2026-12-28): the ORDER BY of a read in C#'s order. Each key is resolved
        /// (<see cref="DataBase.ResolveOrderFields"/>, the identifier guard) and rendered by its field: a string or char through
        /// the provider's Ordinal key (<c>OrdinalOrderTerms</c>, NULL first), a Guid through <c>GuidOrderTerm</c> (SQL Server
        /// orders a uniqueidentifier by its last group), any other key that can be NULL with the NULL-first term
        /// (<c>NullFirstOrderTerms</c>; PostgreSQL put NULL last). Measured before: SQL Server, MySQL, PostgreSQL and TimescaleDB
        /// ordered strings by the column's collation, PostgreSQL put NULL last, SQL Server ordered a Guid by its last group.
        /// </summary>
        internal IDictionary<string, bool>? ExactOrderFields(IEnumerable<Tables.Table> tables, IDictionary<string, bool>? orderFields)
        {
            if (orderFields == null || orderFields.Count == 0) return orderFields;
            var tableList = tables.Where(t => t != null).ToList();
            var dialect = FragmentDialect;
            var result = new Dictionary<string, bool>();
            foreach (var kvp in orderFields)
            {
                var name = DataBase.ResolveOrderFields(tableList, new Dictionary<string, bool> { [kvp.Key] = kvp.Value })!.Keys.Single();
                var field = DataBase.FindFieldIn(tableList, kvp.Key);
                var type = field?.Property?.PropertyType;
                var underlying = type == null ? null : Nullable.GetUnderlyingType(type) ?? type;
                IEnumerable<string> terms;
                if (underlying == typeof(string) || underlying == typeof(char))
                    terms = dialect.OrdinalOrderTerms(name, $"ORDER BY key '{kvp.Key}'");
                else if (underlying == typeof(Guid))
                    terms = type != underlying ? dialect.NullFirstOrderTerms(dialect.GuidOrderTerm(name), name) : new[] { dialect.GuidOrderTerm(name) };
                else if (type != null && (!type.IsValueType || type != underlying))
                    terms = dialect.NullFirstOrderTerms(name, name);
                else
                    terms = new[] { name };
                foreach (var term in terms) result[term] = kvp.Value;
            }
            return result;
        }

        public virtual string IncrementExpression(Fields.AbstractField field, string column, string parameter)
            => column + " + " + parameter;

        /// <summary>
        /// One arithmetic step of a <c>PropertyUpdate.Compute</c> formula over <c>decimal</c> operands (TASK-826).
        /// The default is the native operator, exact for <c>+ - *</c> on an exact numeric type.
        /// </summary>
        /// <remarks>
        /// Division goes through <see cref="ComputedDivide"/>, because each dialect picks the quotient's scale
        /// differently and too few digits can move a value across a rounding midpoint. SQLite overrides this:
        /// its operators go through a double.
        /// </remarks>
        public virtual string ComputedArithmetic(Birko.Data.Stores.ComputedOperator op, string left, string right) => op switch
        {
            Birko.Data.Stores.ComputedOperator.Add => "(" + left + " + " + right + ")",
            Birko.Data.Stores.ComputedOperator.Subtract => "(" + left + " - " + right + ")",
            Birko.Data.Stores.ComputedOperator.Multiply => "(" + left + " * " + right + ")",
            Birko.Data.Stores.ComputedOperator.Divide => ComputedDivide(left, right),
            _ => throw new NotSupportedException($"Operator {op} is not supported."),
        };

        /// <summary>
        /// <c>left / right</c> for a computed set. The dialects override it to widen the quotient's scale: PostgreSQL
        /// keeps about 16 significant digits, MySQL four decimals beyond the dividend, SQL Server as few as six.
        /// </summary>
        public virtual string ComputedDivide(string left, string right) => "(" + left + " / " + right + ")";

        /// <summary>
        /// <c>Math.Round(value, digits, mode)</c> for a computed set, matching C# on an exact numeric value. SQL's
        /// <c>ROUND</c> rounds half away from zero on every server dialect, so <see cref="MidpointRounding.ToEven"/> is
        /// emulated: a value exactly on a midpoint goes to the even neighbour, any other value rounds as <c>ROUND</c> does.
        /// </summary>
        public virtual string ComputedRound(string value, int digits, MidpointRounding mode)
        {
            var native = "ROUND(" + value + ", " + digits.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
            if (mode == MidpointRounding.AwayFromZero) return native;

            var scaled = "(" + value + " * " + Pow10(digits) + ")";
            var truncated = ComputedTruncate(scaled);
            return "(CASE WHEN ABS(" + scaled + " - " + truncated + ") = 0.5"
                + " THEN (" + truncated + " + (" + truncated + " % 2)) * " + Pow10(-digits)
                + " ELSE " + native + " END)";
        }

        /// <summary>The integer part of an exact numeric value (toward zero), for <see cref="ComputedRound"/>.</summary>
        public virtual string ComputedTruncate(string value) => "TRUNC(" + value + ")";

        /// <summary>10 to the power of <paramref name="exponent"/> as an exact numeric literal (<c>100</c>, <c>0.01</c>).</summary>
        protected static string Pow10(int exponent)
        {
            var result = 1m;
            for (var i = 0; i < Math.Abs(exponent); i++) result *= 10m;
            if (exponent < 0) result = 1m / result;
            return result.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The column definition <c>ALTER TABLE … ADD</c> emits: <see cref="FieldDefinition"/>, plus a
        /// <c>DEFAULT</c> of <see cref="Fields.AbstractField.DefaultStoredValue"/> when the column is NOT NULL.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-510. Without the default, a NOT NULL column cannot be added to a table that has rows: SQLite
        /// refuses it outright ("Cannot add a NOT NULL column with default value NULL"), and PostgreSQL and SQL
        /// Server refuse it because the existing rows would violate the constraint. With it, every existing
        /// row reads back as an entity that never assigned the property would. CREATE TABLE does not use this,
        /// so a table created whole carries no column defaults — inserts always name every column, so the
        /// default only ever matters to rows that existed before the column did.
        /// </para>
        /// <para>
        /// No default for an identity column (the server numbers it, and SQL Server refuses DEFAULT beside
        /// IDENTITY), a primary key, or a field with no value-type default (a <c>[Required]</c> string, or the
        /// migrations' property-less fields) — those render exactly as before.
        /// </para>
        /// </remarks>
        public virtual string AddColumnDefinition(Fields.AbstractField field)
        {
            var definition = FieldDefinition(field);
            if (field == null || !field.IsNotNull || field.IsAutoincrement || field.IsPrimary)
            {
                return definition;
            }
            var value = field.DefaultStoredValue;
            return value == null ? definition : definition + DefaultClause(DefaultValueLiteral(value));
        }

        /// <summary>
        /// Renders <c>DEFAULT &lt;literal&gt;</c>. Overridden by MySQL, which refuses a plain literal default on
        /// a TEXT/BLOB column and needs the expression form.
        /// </summary>
        protected virtual string DefaultClause(string literal) => " DEFAULT " + literal;

        /// <summary>
        /// The statement that drops <paramref name="field"/> from <paramref name="tableName"/>. A provider whose column
        /// carries a dependent constraint overrides it (SQL Server's [JsonField] ISJSON check, TASK-1094).
        /// </summary>
        public virtual string DropColumnSql(string tableName, Fields.AbstractField field)
            => "ALTER TABLE " + TableIdentifier(tableName) + " DROP COLUMN " + field.Name;

        /// <summary>
        /// Renders a stored value as a SQL literal for a column <c>DEFAULT</c>, where a parameter cannot be bound.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Not <c>DataBase.InlineConstant</c>: that one is provider-blind by design (it renders predicate
        /// fragments), so it emits a bool as <c>1</c>/<c>0</c> — refused by PostgreSQL as a BOOLEAN default —
        /// and refuses DateTime and Guid outright. A default is DDL for a known provider, so it is rendered here
        /// where the provider can override it. The escaping is still <see cref="SqlLiteral.EscapeLiteral"/>'s.
        /// </para>
        /// <para>
        /// Throws for a type it does not know, rather than rendering something a server may accept with a
        /// different meaning.
        /// </para>
        /// </remarks>
        public virtual string DefaultValueLiteral(object value)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            switch (value)
            {
                case null:
                    throw new ArgumentNullException(nameof(value));
                case bool b:
                    return b ? "1" : "0";
                case string s:
                    return "'" + SqlLiteral.EscapeLiteral(s) + "'";
                case Fields.JsonText json:
                    // TASK-1094: a required [JsonField] added to a populated table back-fills its text (MySQL renders it as
                    // an expression default, DEFAULT ('...'), which a JSON column needs).
                    return "'" + SqlLiteral.EscapeLiteral(json.Value) + "'";
                case Guid g:
                    return "'" + g.ToString("D") + "'";
                case DateTime dt:
                    return "'" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", culture) + "'";
                case DateTimeOffset dto:
                    return "'" + dto.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", culture) + "'";
                case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                    return System.Convert.ToString(value, culture)!;
                default:
                    throw new NotSupportedException(
                        $"{GetType().Name} cannot render a {value.GetType().FullName} as a column default literal.");
            }
        }

        /// <summary>
        /// Converts a DbType to its corresponding CLR type.
        /// Used for DataTable construction in bulk operations.
        /// Override in provider-specific connectors if the platform requires different mappings.
        /// </summary>
        public virtual Type DbTypeToClrType(DbType dbType)
        {
            return dbType switch
            {
                DbType.Boolean => typeof(bool),
                DbType.Byte or DbType.SByte => typeof(byte),
                DbType.Single => typeof(float),
                DbType.Int16 or DbType.UInt16 => typeof(short),
                DbType.Int32 or DbType.UInt32 => typeof(int),
                DbType.Int64 or DbType.UInt64 => typeof(long),
                DbType.Decimal or DbType.VarNumeric or DbType.Currency => typeof(decimal),
                DbType.Double => typeof(double),
                DbType.Guid => typeof(Guid),
                DbType.Date or DbType.DateTime or DbType.DateTime2 or DbType.Time => typeof(DateTime),
                DbType.DateTimeOffset => typeof(DateTimeOffset),
                DbType.Binary or DbType.Object => typeof(byte[]),
                _ => typeof(string),
            };
        }

        /// <summary>
        /// A query answering a count greater than 0 when a table named by the parameter <c>@tableName</c> exists where an
        /// unqualified <c>CREATE TABLE</c> on this connection would put it, or null when the provider has none.
        /// </summary>
        /// <remarks>
        /// SH-M181 (TASK-152): the migration schema builder asked <c>INFORMATION_SCHEMA.TABLES</c> by name alone, which
        /// spans every schema (SQL Server, PostgreSQL) and on MySQL every database on the server. A
        /// <c>CollectionExists</c>-guarded create was then skipped because another database had a table of that name,
        /// and the migration recorded with no table. Each provider scopes it the way its own DDL resolves a bare name.
        /// </remarks>
        public virtual string? TableExistsSql => null;

        /// <summary>
        /// The LIMIT operand that means "no limit", for an OFFSET with no LIMIT (TASK-151): SQLite's <c>-1</c> by
        /// default; MySQL and PostgreSQL override it.
        /// </summary>
        protected virtual string UnboundedLimit => "-1";

        /// <summary>
        /// Quotes a SQL identifier (table or column name) to prevent reserved word conflicts and injection.
        /// Default uses ANSI SQL double quotes. Override for provider-specific quoting.
        /// </summary>
        /// <summary>
        /// The current-time expression for a <c>DEFAULT</c> on a column <see cref="ConvertType"/> types as a date-time.
        /// It is a connector member because the expression must match the column's precision: MySQL refuses
        /// <c>DEFAULT CURRENT_TIMESTAMP</c> on a <c>DATETIME(6)</c> column ("Invalid default value", measured on TASK-656).
        /// </summary>
        public virtual string CurrentTimestampDefault => "CURRENT_TIMESTAMP";

        public virtual string QuoteIdentifier(string identifier)
        {
            return "\"" + identifier.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>
        /// Renders <paramref name="name"/> as a table reference that will be read back out of a
        /// single-quoted SQL literal — e.g. PostgreSQL's <c>regclass</c> arguments. Returns the inner text
        /// only; the caller supplies the surrounding quotes.
        /// </summary>
        /// <remarks>
        /// <b>Quote as an identifier, then escape for the literal — and the two commute.</b> Neither step can
        /// introduce the other's metacharacter: <see cref="QuoteIdentifier"/> emits and doubles only the
        /// identifier quote, <see cref="SqlLiteral.EscapeLiteral"/> doubles only <c>'</c>. So either order
        /// produces the same string, and a caller does not have to get it right.
        /// <para>
        /// That commutativity is <b>measured, not assumed</b>: swapping the two here fails 0 of 555 tests
        /// (TASK-253). It is recorded because the obvious comment to write — "this order is the safe one" —
        /// would be false, and a future reader who "fixes" the order should know nothing depends on it. What
        /// does need pinning is that <i>both</i> quote kinds get doubled, which
        /// <c>RegclassLiteral_EscapesBothQuoteKinds</c> covers.
        /// </para>
        /// <para>
        /// <b>Why the quotes are needed at all.</b> A regclass argument is parsed as an identifier
        /// <i>after</i> the literal is unwrapped, so on a folding provider a bare <c>'Widgets'</c> resolves
        /// to <c>widgets</c> while <c>AbstractConnector.CreateTable</c> created <c>"Widgets"</c> — a missing
        /// relation. TASK-472 measured that on TimescaleDB 2: <c>create_hypertable</c> raised <c>42P01</c>,
        /// <c>IsMissingTableException</c> classified it as a missing table, the handler swallowed it, and
        /// <b>no hypertable existed for any PascalCase entity</b> while a plain table served reads and writes.
        /// </para>
        /// <para>
        /// Contrast <see cref="CatalogueNameLiteral"/>, which needs the opposite treatment for a name that is
        /// compared against a catalogue column rather than re-parsed as an identifier. Two arguments of one
        /// function can need one each, so read both before choosing.
        /// </para>
        /// </remarks>
        public string RegclassLiteral(string name)
            => SqlLiteral.EscapeLiteral(QualifiedIdentifier(name));

        /// <summary>
        /// The opening and closing delimiters <see cref="QuoteIdentifier"/> emits. Override together with it.
        /// </summary>
        /// <remarks>
        /// Exposed so <see cref="QualifiedIdentifier"/> can tell a separator dot from a dot inside a quoted
        /// name without re-deriving each provider's quoting. ANSI double quotes by default (PostgreSQL,
        /// SQLite); MSSql overrides to <c>[</c>/<c>]</c> and MySQL to backticks. A provider that overrides
        /// <see cref="QuoteIdentifier"/> with a different delimiter and forgets these gets a scanner that
        /// cannot see its quotes — so change them in the same edit.
        /// </remarks>
        protected virtual char IdentifierQuoteOpen => '"';

        /// <inheritdoc cref="IdentifierQuoteOpen"/>
        protected virtual char IdentifierQuoteClose => '"';

        /// <summary>
        /// Renders <paramref name="name"/> as a possibly <b>qualified</b> object reference — each
        /// dot-separated part quoted independently, e.g. <c>reporting.evts</c> to
        /// <c>"reporting"."evts"</c>.
        /// </summary>
        /// <remarks>
        /// <b>Why this is not <see cref="QuoteIdentifier"/>.</b> That method quotes its whole argument as ONE
        /// identifier, which is right for a column and for a table name taken from <c>Table.Name</c> — those
        /// are never qualified. Where the name comes from a <i>caller</i> who may qualify it, quoting the whole
        /// string asks for one object whose name literally contains a period. Measured on TimescaleDB 2.29.2 /
        /// PostgreSQL 16.15 (TASK-262):
        /// <code>
        /// create_hypertable('reporting.evts','ts')        -- works
        /// create_hypertable('"reporting.evts2"','ts')     -- 42P01 relation "reporting.evts2" does not exist
        /// create_hypertable('"reporting"."evts3"','ts')   -- works
        /// </code>
        /// <para>
        /// <b>Strictly more capable than emitting the name bare</b>, which is what preceded TASK-253: a bare
        /// qualified name resolves, but a bare <i>mixed-case</i> or spaced part does not. Per-part quoting
        /// handles both — measured, <c>'"reporting"."Evts4"'</c> and <c>'"Rep Ort"."Ev ts"'</c> each created a
        /// hypertable.
        /// </para>
        /// <para>
        /// <b>Only UNQUOTED dots separate.</b> A part the caller already delimited is taken as one name, so a
        /// table genuinely called <c>a.b</c> stays addressable as <c>"a.b"</c> — that is the escape hatch for
        /// the one case splitting gives up, and it is why the split is on unquoted dots rather than on every
        /// dot. Measured blast radius of the trade: 0 of 317 <c>[Table("…")]</c> declarations across the
        /// framework, its tests and all 16 consumer repos contain a dot.
        /// </para>
        /// <para>
        /// <b>Unqualified input is unchanged</b>, which is what keeps TASK-472 intact: <c>Widgets</c> has no
        /// dot, so it is one part and emerges as <c>"Widgets"</c> exactly as before. The store path passes
        /// <c>Table.Name</c> and is unaffected.
        /// </para>
        /// <para>
        /// Escaping is preserved end to end: a part is unwrapped, its doubled delimiters collapsed, then
        /// re-quoted through <see cref="QuoteIdentifier"/>, so an embedded delimiter is re-doubled rather than
        /// passed through. <see cref="RegclassLiteral"/> then escapes the result for the surrounding literal.
        /// </para>
        /// </remarks>
        public string QualifiedIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return QuoteIdentifier(name);
            }

            var open = IdentifierQuoteOpen;
            var close = IdentifierQuoteClose;

            var parts = new List<string>();
            var current = new StringBuilder();
            var inQuotes = false;

            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];

                if (!inQuotes && c == open)
                {
                    inQuotes = true;
                    current.Append(c);
                    continue;
                }

                if (inQuotes && c == close)
                {
                    // A doubled closing delimiter is an escaped literal one, not the end of the part.
                    if (i + 1 < name.Length && name[i + 1] == close)
                    {
                        current.Append(c).Append(c);
                        i++;
                        continue;
                    }
                    inQuotes = false;
                    current.Append(c);
                    continue;
                }

                if (c == '.' && !inQuotes)
                {
                    parts.Add(current.ToString());
                    current.Clear();
                    continue;
                }

                current.Append(c);
            }

            parts.Add(current.ToString());

            for (var i = 0; i < parts.Count; i++)
            {
                parts[i] = QuoteIdentifier(UnwrapIdentifier(parts[i], open, close));
            }

            return string.Join(".", parts);
        }

        /// <summary>
        /// Strips one layer of delimiters from an already-quoted part and collapses its doubled closing
        /// delimiters, so the result can be re-quoted through <see cref="QuoteIdentifier"/> without gaining a
        /// second layer.
        /// </summary>
        private static string UnwrapIdentifier(string part, char open, char close)
        {
            if (part.Length < 2 || part[0] != open || part[part.Length - 1] != close)
            {
                return part;
            }

            return part.Substring(1, part.Length - 2).Replace(
                new string(close, 2), close.ToString());
        }

        /// <summary>
        /// Renders <paramref name="name"/> as a bare object name that will be read back out of a
        /// single-quoted SQL literal and compared <b>literally</b> against a catalogue column — PostgreSQL's
        /// <c>name</c> arguments, matched against <c>pg_attribute.attname</c> and friends. Returns the inner
        /// text only; the caller supplies the surrounding quotes.
        /// </summary>
        /// <remarks>
        /// <b>Pre-folds when the provider folds, which is the opposite of quoting.</b> The parser never sees
        /// an identifier here — the text is compared as data — so the folding that makes an ordinary
        /// identifier reference resolve does not happen, and the name must arrive in the form the catalogue
        /// stores. On PostgreSQL that is folded, because column definitions are emitted bare
        /// (<see cref="FoldsUnquotedIdentifiers"/>).
        /// <para>
        /// Adding quotes here instead would be actively wrong: the comparison is textual, so
        /// <c>'"Ts"'</c> would be looked up with its quotes included and match nothing. TASK-472 measured the
        /// unfolded form as <c>42703 column "Ts" does not exist</c> — the loud half of that defect, hidden
        /// only because the shipped default time column was already lower case and matched a folded property
        /// by luck.
        /// </para>
        /// </remarks>
        public string CatalogueNameLiteral(string name)
            => SqlLiteral.EscapeLiteral(StoredColumnName(name));

        /// <summary>
        /// The name a column declared as <paramref name="name"/> is stored under: folded where the provider
        /// folds the bare identifier this framework emits (<see cref="FoldsUnquotedIdentifiers"/>), else as
        /// declared. The one producer <see cref="CatalogueNameLiteral"/> and the schema-drift check share.
        /// </summary>
        public string StoredColumnName(string name)
            => FoldsUnquotedIdentifiers ? name.ToLowerInvariant() : name;

        /// <summary>
        /// How a stored column name is matched against <see cref="StoredColumnName"/>: the way the provider
        /// resolves the bare identifier this framework emits.
        /// </summary>
        /// <remarks>
        /// ⚠ <b>Exact where the provider folds.</b> On PostgreSQL a column stored as <c>"SupplierVatin"</c> is
        /// not the column a bare <c>SupplierVatin</c> reaches, so matching it case-insensitively reported a
        /// table clean that every query on it failed against (<c>42703</c>, TASK-610). Elsewhere the
        /// provider resolves the reference case-insensitively, and so does this. Virtual for a provider whose
        /// resolution depends on configuration rather than on the dialect; the SQL connectors answer it from
        /// <c>IdentifierCaseSensitivitySql</c> (TASK-611).
        /// </remarks>
        public virtual StringComparer StoredColumnNameComparer
            => FoldsUnquotedIdentifiers ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

        /// <summary>
        /// Converts a CLR value into the form the storage layer actually persists, before it is bound
        /// to a <see cref="DbParameter"/>. Today that means one thing: unwrapping an enum to its
        /// underlying integral value.
        /// <para>
        /// <see cref="Fields.AbstractField.CreateField"/> maps every enum property to an
        /// <see cref="Fields.IntegerField"/>, so an enum column holds INTEGER. Enum EQUALITY never needed
        /// help — the C# compiler lifts <c>x.Status == Foo</c> to the underlying integral type inside the
        /// expression tree — but the members of a collection in <c>set.Contains(x.Status)</c>, and an enum
        /// in an <c>UPDATE … SET</c>, reach the parameter still boxed as the enum, leaving each provider
        /// to guess. Microsoft.Data.Sqlite happens to convert them; Npgsql rejects an unmapped CLR enum
        /// outright. Binding the integral value the column actually stores removes the guess.
        /// </para>
        /// <para>
        /// This is hardening, NOT the cause of the zero-rows defect that prompted it — that was
        /// <c>DataBase.IsNonOperandArgument</c> (see Symbio TASK-249/TASK-254 and
        /// <c>SqlEnumInPredicateTests</c>).
        /// </para>
        /// <para>
        /// Every <see cref="ConvertParameterValue"/> override must funnel its value through here (by calling
        /// the base), because <see cref="AddParameter"/> applies only the most-derived conversion.
        /// </para>
        /// </summary>
        public static object? NormalizeParameterValue(object? value)
        {
            if (value == null) return null;
            var type = value.GetType();
            // Boxed nullable enums arrive already unwrapped to the underlying enum type.
            if (!type.IsEnum) return value;
            return System.Convert.ChangeType(
                value,
                Enum.GetUnderlyingType(type),
                System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Binds <paramref name="value"/> to <paramref name="name"/> on <paramref name="command"/>. A name the
        /// command already holds is replaced, never added twice: the multi-row insert re-binds the same names
        /// for every row.
        /// </summary>
        /// <remarks>
        /// TASK-836: not virtual (rule 12). The per-provider conversion is <see cref="ConvertParameterValue"/> and
        /// the per-provider parameter shape is <see cref="CreateParameter(DbCommand, string, object)"/>; this method
        /// owns only the overwrite bookkeeping, so the fast path below shares the providers' conversions.
        /// <para>
        /// TASK-852 (rule 28): a re-bound name gets a newly created parameter in the same position, so the typing
        /// <see cref="CreateParameter(DbCommand, string, object)"/> applies has one producer. Assigning only
        /// <c>Value</c> kept the first value's type: on SQL Server a nullable <c>DateTime</c> column whose first row
        /// was null sent every later row as an inferred <c>datetime</c>, stored rounded to ~3.33 ms (measured).
        /// </para>
        /// </remarks>
        public DbCommand AddParameter(DbCommand command, string name, object? value)
        {
            value = ConvertParameterValue(value);
            // IndexOf is a linear scan on SqliteParameterCollection and SqlParameterCollection.
            var index = command.Parameters.IndexOf(name);
            if (index >= 0)
            {
                command.Parameters[index] = CreateParameter(command, name, value);
                return command;
            }
            command.Parameters.Add(CreateParameter(command, name, value));
            return command;
        }

        /// <summary>
        /// TASK-836: <see cref="AddParameter"/> without the name lookup, for a name the command cannot already hold.
        /// Only <see cref="SqlBuilderContext.AddParameter"/> calls it, and only for a name it generated at the command's
        /// current parameter count (<see cref="SqlBuilderContext.GenerateParameterName"/>'s strictly increasing
        /// <c>_{count}</c> suffix). Without it, an IN list of n values cost n linear scans.
        /// </summary>
        internal DbCommand AddUniqueParameter(DbCommand command, string name, object? value)
        {
            command.Parameters.Add(CreateParameter(command, name, ConvertParameterValue(value)));
            return command;
        }

        /// <summary>
        /// The value a parameter is bound with. A provider override must call the base first
        /// (<see cref="NormalizeParameterValue"/>).
        /// </summary>
        protected virtual object? ConvertParameterValue(object? value) => NormalizeParameterValue(value);

        /// <summary>
        /// Creates a new parameter holding an already converted <paramref name="value"/> (null binds
        /// <see cref="DBNull"/>). A provider override may type the parameter, as SQL Server does for a <c>DateTime</c>.
        /// </summary>
        protected virtual DbParameter CreateParameter(DbCommand command, string name, object? value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            // TASK-1094: a [JsonField] value is bound as its text; a provider with a JSON parameter type types it first.
            parameter.Value = Fields.JsonText.Unwrap(value) ?? DBNull.Value;
            return parameter;
        }

        /// <summary>
        /// Builds a SQL condition clause. Allocates one StringBuilder for the entire
        /// condition tree (shared across all nested levels).
        /// </summary>
        public virtual string ConditionDefinition(Conditions.Condition condition, DbCommand command)
        {
            if (condition == null) return string.Empty;
            // TASK-137: a tree that constrains nothing renders no WHERE, exactly like `x => true`. On a read
            // that is read-everything; on a destructive statement it is what AddRequiredWhere refuses.
            if (IsAlwaysTrueCondition(condition)) return string.Empty;
            var sb = new StringBuilder();
            AppendConditionTo(sb, condition, command);
            return sb.ToString();
        }

        /// <summary>
        /// The always-false constant. Emitted for a predicate that legitimately matches no row: an empty
        /// <c>IN</c> (<see cref="Strategies.InConditionStrategy"/>), which is also how <c>_ =&gt; false</c>
        /// (<c>DataBase.MakeFalseCondition</c>) and an ordering against <c>null</c> are represented, and any group
        /// that reduces to always-false (<c>A AND FALSE</c>, <c>NOT (A OR TRUE)</c>).
        /// </summary>
        /// <remarks>
        /// There is deliberately <b>no always-TRUE counterpart</b> (TASK-137). An always-false term cannot be
        /// dropped — <c>A AND FALSE</c> is <c>FALSE</c>, not <c>A</c> — so it has to be rendered, and
        /// <c>1 = 0</c> carries no injection connotation. An always-true term is the opposite on both counts:
        /// it can always be reduced away, and the constant that would express it (<c>1 = 1</c>) is the
        /// signature of <c>' OR 1=1--</c>. It is therefore reduced by
        /// <see cref="IsAlwaysTrueCondition"/> rather than emitted.
        /// </remarks>
        public const string AlwaysFalseSql = "1 = 0";

        /// <summary>
        /// True when <paramref name="condition"/> constrains nothing, i.e. it matches every row (TASK-137).
        /// <b>The single producer of that verdict</b>: the renderer below reduces such terms away, and
        /// <see cref="WouldTargetEveryRow"/> refuses a destructive statement built from them. Two
        /// implementations of "means everything" is how a scope guard ends up agreeing with itself and
        /// disagreeing with the emitted SQL.
        /// </summary>
        /// <remarks>
        /// <para>The verdict is <see cref="ConstantTruth"/>'s, which reduces the whole tree with three-valued
        /// logic. The leaf it starts from is an <c>IN</c> with no values: "in the empty set" is false of every row
        /// and "not in the empty set" true of every row. The latter used to render <c>1 = 1</c> — which satisfied
        /// <see cref="AddRequiredWhere"/>'s "something was rendered" test with a tautology, so
        /// <c>Delete(x =&gt; !empty.Contains(x.Col))</c> emptied the table and reported success. Measured:
        /// 0 of 3 rows left, no exception.</para>
        /// <para>This is not <c>DataBase.IsExplicitAllRows</c> and must not be confused with it. That one asks
        /// "did the caller explicitly say every row", and answers yes only for a single normalized constant
        /// node — the deliberate <c>DeleteAll()</c> synonym. This one asks "does this tree happen to reduce to
        /// every row", which is the case TASK-109 refuses.</para>
        /// </remarks>
        public static bool IsAlwaysTrueCondition(Conditions.Condition? condition)
            => condition != null && ConstantTruth(condition) == true;

        /// <summary>
        /// TASK-861 — what <paramref name="condition"/> answers for every row: <c>true</c> (it matches every row),
        /// <c>false</c> (it matches none), or <c>null</c> when the answer depends on the row. <b>The one producer</b> of
        /// the constant reduction: the whole-table guard (<see cref="WouldTargetEveryRow"/>), the renderer and the SQL
        /// bulk stores' read-then-write path all ask it.
        /// </summary>
        /// <remarks>
        /// <para><b>The leaf.</b> An <c>IN</c> with no values is false: the empty <c>Contains</c>, <c>_ =&gt; false</c>
        /// (<c>DataBase.MakeFalseCondition</c>) and an ordering against a <c>null</c> value (<c>DataBase.ComparedWithNull</c>)
        /// are all represented that way. Every other leaf depends on the row.</para>
        /// <para><b>The group.</b> A group's children all share the group's separator (the parser expresses precedence by
        /// nesting, never by a mixed unparenthesized chain) and reduce with Kleene logic: <c>X AND FALSE</c> is FALSE,
        /// <c>X OR TRUE</c> is TRUE, <c>X AND TRUE</c> and <c>X OR FALSE</c> are X. <see cref="Conditions.Condition.IsNot"/>
        /// then inverts a constant: <c>NOT FALSE</c> is TRUE.</para>
        /// <para><b>Why three values (TASK-861).</b> The reduction used to track only "always true", so a negation could
        /// only ever turn a group into always-false. <c>!(empty.Contains(x.A) &amp;&amp; x.A &gt; 0)</c> rendered
        /// <c>NOT (1 = 0 AND …)</c>, a non-empty WHERE that is true of every row, and Delete and Update wrote every row
        /// with no exception on all four SQL providers (measured; 6 of 6). The guard has to reduce on what the tree
        /// means, not on whether text was rendered (rule 3).</para>
        /// </remarks>
        public static bool? ConstantTruth(Conditions.Condition condition)
        {
            bool? value;
            var subConditions = condition.SubConditions;
            if (subConditions?.Any() == true)
            {
                value = ConstantChain(subConditions.Select(sub => (condition.IsOr, ConstantTruth(sub))));
            }
            else if (condition.Type == Conditions.ConditionType.In && !HasAnyValue(condition.Values))
            {
                value = false;
            }
            else
            {
                return null;
            }

            return condition.IsNot ? !value : value;
        }

        /// <summary>
        /// Reduces a chain of <c>(joinsWithOr, constant)</c> terms with three-valued logic (see <see cref="ConstantTruth"/>).
        /// <para>Shared by groups (where every term carries the group's separator) and by the flat
        /// <see cref="ConditionDefinition(IEnumerable{Conditions.Condition}, DbCommand)"/> list, where each
        /// term brings its own. AND binds tighter than OR, so the chain is a series of AND-runs OR'd together.
        /// Written this way so the flat mixed case — <c>A OR TRUE AND B</c>, which is <c>A OR (TRUE AND B)</c> and NOT
        /// always-true — cannot be over-reduced. An empty chain constrains nothing that can be told: <c>null</c>.</para>
        /// </summary>
        private static bool? ConstantChain(IEnumerable<(bool JoinsWithOr, bool? Value)> terms)
        {
            bool? chain = false;    // OR's identity
            bool? run = true;       // AND's identity
            bool first = true;

            foreach (var (joinsWithOr, value) in terms)
            {
                if (!first && joinsWithOr)
                {
                    chain = Or(chain, run);
                    run = true;
                }
                run = And(run, value);
                first = false;
            }

            return first ? null : Or(chain, run);

            static bool? And(bool? a, bool? b) => a == false || b == false ? false : a == true && b == true ? true : null;
            static bool? Or(bool? a, bool? b) => a == true || b == true ? true : a == false && b == false ? false : null;
        }

        /// <summary>True when a chain of terms, each with its own separator, matches every row.</summary>
        private static bool IsAlwaysTrueChain(IList<Conditions.Condition> terms)
            => ConstantChain(terms.Select((term, i) => (i > 0 && term.IsOr, ConstantTruth(term)))) == true;

        /// <summary>True when <paramref name="values"/> holds at least one element. Enumerates; stops at the first.</summary>
        private static bool HasAnyValue(System.Collections.IEnumerable? values)
        {
            if (values == null) return false;
            foreach (var _ in values) return true;
            return false;
        }

        /// <summary>
        /// Appends the SQL for <paramref name="condition"/> to a shared <paramref name="sb"/>,
        /// avoiding per-level StringBuilder allocations in nested AND/OR trees.
        /// </summary>
        /// <remarks>
        /// Callers must skip a condition for which <see cref="IsAlwaysTrueCondition"/> holds — it has no
        /// rendering, which is the point (TASK-137). A group that reduces to always-<i>false</i>
        /// (<c>NOT (A OR TRUE)</c>, <c>A AND FALSE</c>) renders <see cref="AlwaysFalseSql"/> rather than its terms
        /// (TASK-861).
        /// </remarks>
        private void AppendConditionTo(StringBuilder sb, Conditions.Condition condition, DbCommand command)
        {
            if (condition.SubConditions?.Any() != true)
            {
                sb.Append(BuildSingleCondition(condition, command));
                return;
            }

            if (ConstantTruth(condition) == false)
            {
                sb.Append(AlwaysFalseSql);
                return;
            }

            AppendSubConditionsTo(sb, condition, command);
        }

        /// <summary>
        /// Appends nested sub-conditions to <paramref name="sb"/> using the parent's IsOr flag
        /// as the join operator — no in-place mutation of sub.IsOr.
        /// Wraps in parentheses when there are two or more children, or when the group is negated.
        /// A negated group (parent IsNot, produced by <c>!(a &amp;&amp; b)</c> / <c>!(a || b)</c> or a
        /// negated comparison that became a single-child group) is prefixed with <c>NOT</c> so the
        /// negation binds the whole group — otherwise the flag would be silently dropped and the filter
        /// would match the OPPOSITE rows.
        /// </summary>
        private void AppendSubConditionsTo(StringBuilder sb, Conditions.Condition condition, DbCommand command)
        {
            var separator = condition.IsOr ? " OR " : " AND ";
            int startIndex = sb.Length;
            int count = 0;
            foreach (var sub in condition.SubConditions!)
            {
                // TASK-137: an always-true child is reduced away rather than rendered — `A AND TRUE` is `A`,
                // and there is no constant for TRUE that is not an injection lookalike. TASK-861: likewise an
                // always-false child of an OR — `A OR FALSE` is `A`. The caller has already established that the
                // group as a whole is neither constant (ConstantTruth), so an AND group holds no FALSE child and an
                // OR group no TRUE one here, and at least one child depends on the row.
                if (ConstantTruth(sub) == !condition.IsOr) continue;

                if (count > 0) sb.Append(separator);
                AppendConditionTo(sb, sub, command);
                count++;
            }
            if (count >= 1 && (count > 1 || condition.IsNot))
            {
                sb.Insert(startIndex, '(');
                sb.Append(')');
            }
            if (count >= 1 && condition.IsNot)
            {
                sb.Insert(startIndex, "NOT ");
            }
        }

        /// <summary>
        /// Builds SQL for a single condition using the appropriate strategy.
        /// </summary>
        private string BuildSingleCondition(Conditions.Condition condition, DbCommand command)
        {
            if (string.IsNullOrEmpty(condition.Name))
                throw new InvalidOperationException("Condition name cannot be null or empty for non-subconditions");

            if (!_conditionStrategyMap.TryGetValue(condition.Type, out var strategy))
                throw new NotSupportedException($"Condition type {condition.Type} is not supported");

            var context = new SqlBuilderContext(this);
            return strategy.BuildSql(InFragmentDialect(condition), command, context);
        }

        /// <summary>
        /// TASK-856 — how this provider renders a value fragment in a filter: the portable form, with this provider's
        /// <see cref="ComputedRound"/> (TASK-857), unless a provider compares it wrongly too (SQLite's decimals).
        /// </summary>
        protected virtual Conditions.SqlValueFragmentDialect FragmentDialect
            => _fragmentDialect ??= Conditions.SqlValueFragmentDialect.WithRounding(ComputedRound);

        private Conditions.SqlValueFragmentDialect? _fragmentDialect;

        /// <summary>TASK-869 — <see cref="FragmentDialect"/>, for the condition strategies (a string comparison's exact form).</summary>
        internal Conditions.SqlValueFragmentDialect RenderDialect => FragmentDialect;

        private Conditions.Condition InFragmentDialect(Conditions.Condition condition)
        {
            var dialect = FragmentDialect;
            if (ReferenceEquals(dialect, Conditions.SqlValueFragmentDialect.Portable) || condition.NameFragment == null)
                return condition;
            var values = condition.IsField && condition.FieldFragment != null
                ? new object[] { condition.FieldFragment(dialect) }
                : condition.Values;
            var rendered = condition.Copy(values, condition.SubConditions);
            rendered.Name = condition.NameFragment(dialect);
            return rendered;
        }

        /// <summary>
        /// Builds SQL for multiple conditions using a single shared StringBuilder.
        /// </summary>
        public virtual string ConditionDefinition(IEnumerable<Conditions.Condition>? conditions, DbCommand command)
        {
            if (conditions == null) return string.Empty;
            var terms = conditions as IList<Conditions.Condition> ?? conditions.ToList();
            if (terms.Count == 0) return string.Empty;

            // TASK-137: same reduction as the single-condition overload. Each term brings its own separator
            // here, so the AND-run algebra in IsAlwaysTrueChain is what decides whether the whole flat chain
            // means everything — `A OR TRUE AND B` is `A OR (TRUE AND B)`, which does not.
            if (IsAlwaysTrueChain(terms))
                return string.Empty;

            var sb = new StringBuilder();
            int count = 0;
            bool inheritedOr = false;
            foreach (var term in terms)
            {
                // An always-true term is dropped from its AND-run. Sound whatever the surrounding precedence:
                // `X AND TRUE` is `X`, and the chain-level reduction above has already handled the case where
                // dropping it would leave a run that is itself always-true.
                if (IsAlwaysTrueCondition(term))
                {
                    // A dropped term that OPENED a run hands its OR to whichever term takes over that run —
                    // otherwise `A OR TRUE AND B` would render `A AND B`, silently narrowing the result to the
                    // intersection. (`A OR TRUE AND B` is `A OR (TRUE AND B)`, i.e. `A OR B`.)
                    if (count > 0 && term.IsOr) inheritedOr = true;
                    continue;
                }

                if (count > 0) sb.Append(term.IsOr || inheritedOr ? " OR " : " AND ");
                inheritedOr = false;
                AppendConditionTo(sb, term, command);
                count++;
            }
            return sb.ToString();
        }

        /// <summary>
        /// Generates a CREATE INDEX SQL statement for the given table and index definition.
        /// Override in provider-specific connectors if the DDL syntax differs.
        /// </summary>
        /// <param name="conditional">
        /// When true (the default) the statement is an <i>ensure</i>: it must not fail because the index is
        /// already present. Providers express that natively via <c>IF NOT EXISTS</c>; MySQL has no such form
        /// and instead relies on <see cref="IsIndexAlreadyExistsException"/> at the
        /// <c>CreateIndexes</c> funnel. When false the statement is a plain <i>create</i> that fails if the
        /// index exists, which is what <c>CreateIndexes(..., throwIfExists: true)</c> asks for.
        /// </param>
        /// <remarks>
        /// TASK-245 — <b>column identifiers are emitted BARE, table identifiers quoted</b>, per
        /// CLAUDE.md § Conventions. This is not cosmetic: <c>CreateTable</c> emits column definitions bare,
        /// so on PostgreSQL every column is stored case-folded, and a quoted <c>"Status"</c> here could not
        /// resolve it — measured on PostgreSQL 16 as <c>ERROR 42703: column "Status" does not exist</c>,
        /// which meant <b>no declared PascalCase index could be created on PostgreSQL at all</b>. Do not
        /// "restore" the quoting from symmetry with the table name; the base-table DDL is what settles it.
        /// </remarks>
        public virtual string CreateIndexSql(string tableName, Tables.IndexDefinition index, bool conditional = true)
        {
            var columns = string.Join(", ", index.Columns.Select(c =>
                c.ColumnName + (c.IsDescending ? " DESC" : "")));

            var unique = index.Unique ? "UNIQUE " : "";
            var ifNotExists = conditional ? "IF NOT EXISTS " : "";
            return $"CREATE {unique}INDEX {ifNotExists}{QuoteIdentifier(index.Name)} ON {TableIdentifier(tableName)} ({columns})"
                 + IndexPredicateClause(index);
        }

        /// <summary>
        /// Whether this provider can restrict an index to a subset of rows — PostgreSQL/SQLite call it a
        /// partial index, MSSql a filtered index. Default <c>true</c>; <b>false on MySQL alone</b>, which
        /// accepts no <c>WHERE</c> on <c>CREATE INDEX</c> at all (measured on 8.4.11 as
        /// <c>ERROR 1064</c>, a syntax error).
        /// </summary>
        /// <remarks>
        /// TASK-273, in the family of <see cref="SupportsTransactionalDdl"/> and
        /// <see cref="FoldsUnquotedIdentifiers"/>: stated once, consulted by the funnel and by this emitter,
        /// never re-derived as an inline <c>is MySQLConnector</c> test at a call site.
        /// <para>
        /// <b>What "false" costs is asymmetric between the two predicate polarities, and that asymmetry is the
        /// policy rather than an oversight.</b> An <c>IS NOT NULL</c> term is <i>dropped</i> where this is
        /// false: MySQL treats NULLs as distinct, so the unfiltered index it emits enforces the same rule the
        /// filtered one would. An <c>IS NULL</c> term cannot be dropped — measured on all four providers, a
        /// full unique index rejects a row whose duplicate is soft-deleted, so dropping the term would make
        /// the constraint <b>stricter</b> than declared and refuse legitimate rows. That case is refused at
        /// <c>CreateIndexes</c> instead.
        /// </para>
        /// <para>
        /// A future <i>general</i> predicate (<c>WHERE IsActive = 1</c>) must <b>refuse</b> here rather than
        /// drop, in both polarities: nothing about it is behaviour-preserving.
        /// </para>
        /// </remarks>
        public virtual bool SupportsPartialIndexes => true;

        /// <summary>
        /// Renders the partial/filtered tail — <c> WHERE a IS NOT NULL AND b IS NULL</c> — or the empty
        /// string when there is nothing to filter (the overwhelming majority, and the reason an ordinary
        /// index's DDL is byte-identical to what it was before TASK-273).
        /// </summary>
        /// <remarks>
        /// Column identifiers are emitted <b>bare</b>, like the key columns above and for the same measured
        /// reason: <c>CreateTable</c> emits column definitions bare, so PostgreSQL stores the case-folded
        /// name and a quoted <c>"Status"</c> cannot resolve it (§ Conventions). <c>MSSqlConnector</c>
        /// overrides this with bracket-quoted columns, consistent with its own key-column list.
        /// <para>
        /// Where <see cref="SupportsPartialIndexes"/> is false the <c>IS NOT NULL</c> terms are dropped and
        /// an <c>IS NULL</c> term <b>throws</b> — § TASK-137's rule that a renderer asked to produce
        /// something it cannot express refuses rather than emitting a quietly different statement. The
        /// funnel refuses first, so this is the backstop for a direct caller.
        /// </para>
        /// </remarks>
        protected virtual string IndexPredicateClause(Tables.IndexDefinition index)
        {
            if (index.Predicates == null || index.Predicates.Count == 0)
            {
                return string.Empty;
            }

            var terms = new List<string>();
            foreach (var predicate in index.Predicates)
            {
                if (!SupportsPartialIndexes)
                {
                    if (!CanDropIndexPredicate(index, predicate))
                    {
                        throw new InvalidOperationException(UnexpressiblePredicateMessage(index, predicate));
                    }
                    continue;
                }
                terms.Add($"{PredicateColumn(predicate.ColumnName)} IS {(predicate.RequireNull ? "NULL" : "NOT NULL")}");
            }

            return terms.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", terms);
        }

        /// <summary>
        /// Whether a predicate this provider cannot express may be <b>dropped</b> — i.e. whether the
        /// unfiltered index enforces the same thing the declaration asked for.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-273, corrected at its close gate. One producer for the emitter and for
        /// <c>CreateIndexes</c>' pre-check, because the two must not disagree about which declarations are
        /// honourable — the same discipline § Conventions applies to scope and to identifier resolution.
        /// </para>
        /// <para>
        /// <b>Three cases, and the middle one is the correction.</b>
        /// </para>
        /// <list type="number">
        /// <item><b>A non-unique index enforces nothing</b>, so dropping a term only widens the set of rows
        /// it covers: bigger index, identical semantics. Droppable — and refusing it would leave a declared
        /// optimisation absent on this provider for no correctness benefit.</item>
        /// <item><b>A UNIQUE index whose <c>IS NOT NULL</c> column is one of its own key columns</b> is
        /// droppable, and only because this provider treats NULLs as distinct: a row with NULL there has a
        /// distinct key and so is already exempt from the constraint. That is the whole argument, and it does
        /// <b>not</b> survive the column not being part of the key — a
        /// <c>UNIQUE (TenantGuid, Number) WHERE ApprovedAt IS NOT NULL</c> dropped to
        /// <c>UNIQUE (TenantGuid, Number)</c> starts rejecting two unapproved drafts that share a number,
        /// which the declaration explicitly permits. Stricter than declared, silently — the exact harm the
        /// <c>WhereNull</c> refusal exists to prevent, arriving through the polarity that looked safe.</item>
        /// <item><b>Everything else is refused</b>: any <c>IS NULL</c> term on a unique index (dropping it
        /// makes the constraint cover soft-deleted rows too), and any <c>IS NOT NULL</c> term over a non-key
        /// column of a unique index.</item>
        /// </list>
        /// <para>
        /// Comparison is case-insensitive: both names come from the same metadata producer today, but the
        /// second index lane is caller-fed (see TASK-274) and a case difference there must not silently turn
        /// a droppable term into a refused one.
        /// </para>
        /// </remarks>
        protected virtual bool CanDropIndexPredicate(Tables.IndexDefinition index, Tables.IndexPredicate predicate)
        {
            if (!index.Unique)
            {
                return true;
            }
            if (predicate.RequireNull)
            {
                return false;
            }
            return index.Columns.Any(c => string.Equals(c.ColumnName, predicate.ColumnName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Throws when <paramref name="index"/> carries a predicate this provider cannot express and whose
        /// omission would change what the index means.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-273 introduced this at <c>AbstractConnector.CreateIndexes</c>; TASK-274 moved it here and made
        /// it <c>public</c>, because a second caller appeared. <c>SqlIndexManager.CreateAsync</c> reaches
        /// <c>CreateIndexSql</c> <b>directly</b> rather than through that funnel, and once the
        /// <c>IIndexManager</c> lane learned to carry predicates (via <c>IndexDefinition.Sparse</c>) it needed
        /// the same refusal. One producer, so the two callers cannot disagree about which declarations are
        /// honourable — the alternative was the same check written twice, which is how this repository's
        /// guards have drifted before.
        /// </para>
        /// <para>
        /// Refuse <b>before</b> the statement is built: a callback exception inside <c>DoDdlCommand</c> is
        /// re-wrapped by <c>InitException</c> as a bare <c>Exception</c>, which no
        /// <c>catch (InvalidOperationException)</c> can select.
        /// </para>
        /// </remarks>
        public void RequireExpressiblePredicates(Tables.IndexDefinition index)
        {
            if (SupportsPartialIndexes || index?.Predicates == null || index.Predicates.Count == 0)
            {
                return;
            }

            var unexpressible = index.Predicates.FirstOrDefault(p => !CanDropIndexPredicate(index, p));
            if (unexpressible == null)
            {
                return;
            }

            throw new InvalidOperationException(UnexpressiblePredicateMessage(index, unexpressible));
        }

        /// <summary>
        /// The refusal text for a predicate that can be neither expressed nor dropped. Names the reason and
        /// the ways out — § SH-H037: a guard whose message only says "no" gets reached around.
        /// </summary>
        protected string UnexpressiblePredicateMessage(Tables.IndexDefinition index, Tables.IndexPredicate predicate)
        {
            var clause = predicate.RequireNull ? "WhereNull" : "WhereNotNull";
            var why = predicate.RequireNull
                ? "without it the index is a full unique index, which also covers the rows the predicate excludes — "
                  + "so it would reject a value legitimately reused after a soft delete"
                : $"'{predicate.ColumnName}' is not one of this index's key columns, so dropping the term would apply the "
                  + "UNIQUE constraint to rows the declaration excludes and reject values it permits";

            return $"Index '{index.Name}' declares {clause} on '{predicate.ColumnName}', and this provider supports no "
                 + "partial index (MySQL: CREATE INDEX takes no WHERE clause, ERROR 1064). The term cannot simply be "
                 + $"dropped: {why} — a stricter constraint than the one declared. Either remove the {clause} declaration "
                 + "and enforce it in the application, or keep this entity off this provider.";
        }

        /// <summary>
        /// How a predicate column is spelled. Bare by default; overridden where the provider's own column
        /// lists are quoted, so a predicate never disagrees with the key columns beside it.
        /// </summary>
        protected virtual string PredicateColumn(string columnName) => columnName;

        /// <summary>
        /// Whether <paramref name="ex"/> reports that the index a <i>conditional</i> create asked for is
        /// <b>already present</b> — not that it could not be built.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-245. Default <c>false</c>, and that is the whole behaviour off MySQL: SQLite and PostgreSQL
        /// emit <c>IF NOT EXISTS</c> and MSSql synthesises a <c>sys.indexes</c> guard, so on those three the
        /// condition never reaches the client and there is nothing to classify. MySQL supports no
        /// conditional form for <c>CREATE INDEX</c> at all, so it emits the plain statement and answers this
        /// question instead.
        /// </para>
        /// <para>
        /// <b>"Already there" is not "unbuildable", and the distinction is the whole point.</b> On MySQL the
        /// two are different codes — 1061 <c>Duplicate key name</c> versus 1062 <c>Duplicate entry</c> — so
        /// tolerating the former cannot swallow the latter, and TASK-204's contract that a genuinely
        /// unbuildable index is recorded (schema-ensure) or thrown (explicit call) is untouched. An
        /// implementation must match on the provider's error <b>code</b>, never on message text, and must
        /// walk <c>InnerException</c>: <c>AbstractConnector.InitException</c> re-wraps every command failure.
        /// </para>
        /// </remarks>
        public virtual bool IsIndexAlreadyExistsException(Exception ex) => false;

        /// <summary>
        /// Whether <paramref name="ex"/> reports that the index a <i>conditional</i> drop asked for is
        /// <b>already absent</b> — the mirror of <see cref="IsIndexAlreadyExistsException"/>.
        /// </summary>
        /// <remarks>
        /// TASK-249. Default <c>false</c>, and off MySQL that is the whole behaviour: every other provider's
        /// <see cref="DropIndexSql"/> carries <c>IF EXISTS</c>, so dropping an absent index is a server-side
        /// no-op and nothing reaches the client. MySQL accepts no <c>IF EXISTS</c> on <c>DROP INDEX</c>, so it
        /// answers here instead (error 1091).
        /// <para>
        /// This exists so <c>IIndexManager</c> is uniform across providers for the whole verb family rather
        /// than for <c>CreateAsync</c> alone — fixing create and leaving drop would ship a manager whose
        /// create tolerates "already there" beside a drop that throws for "already gone", on one provider
        /// only. Note the connector's own <c>DropIndexes</c> deliberately does <b>not</b> consult this: a
        /// caller naming a specific index to drop should fail loudly, and the migrations drop step depends on
        /// that.
        /// </para>
        /// </remarks>
        public virtual bool IsIndexMissingException(Exception ex) => false;

        /// <summary>
        /// Whether <paramref name="ex"/> reports a <b>UNIQUE / PRIMARY KEY violation</b> on a write — the
        /// database refusing a row because another row already holds that key.
        /// </summary>
        /// <remarks>
        /// TASK-529, for the SQL event store: a concurrent append at an existing (aggregate, version) must
        /// surface as a typed concurrency conflict, and only the unique index can decide that across
        /// processes. Default <c>false</c>; each provider matches its own error <b>code</b>, never message
        /// text, and walks <c>InnerException</c> — <c>AbstractConnector.InitException</c> re-wraps every
        /// command failure. SQLite 19 / extended 2067 (UNIQUE) or 1555 (PRIMARY KEY); SQL Server 2601 / 2627;
        /// PostgreSQL SQLSTATE 23505; MySQL 1062. ⚠ MySQL 1062 is also what an index <i>build</i> over
        /// duplicate data reports — this answers about the exception, so ask it only of a write.
        /// </remarks>
        public virtual bool IsUniqueViolationException(Exception ex) => false;

        /// <summary>
        /// Whether a statement the server refuses aborts the enclosing transaction, so every later statement in it fails
        /// until it is rolled back (PostgreSQL: <c>25P02</c>). Where true, a write a caller may retry runs inside a
        /// savepoint (<see cref="Birko.Data.Stores.IRetryableWriteStore"/>, TASK-694). Measured false on SQL Server,
        /// MySQL and SQLite: their transaction stays usable after a refused statement.
        /// </summary>
        public virtual bool AbortsTransactionOnError => false;

        /// <summary>
        /// Generates a DROP INDEX SQL statement.
        /// Override in provider-specific connectors if the DDL syntax differs (e.g. MSSQL).
        /// </summary>
        public virtual string DropIndexSql(string tableName, Tables.IndexDefinition index)
        {
            // TASK-272: an index lives in its table's schema, which need not be on the search path.
            var (schema, _) = PhysicalTable(tableName);
            var name = schema == null ? QuoteIdentifier(index.Name) : QuoteIdentifier(schema) + "." + QuoteIdentifier(index.Name);
            return $"DROP INDEX IF EXISTS {name}";
        }

        /// <summary>
        /// Whether this provider's limit/offset syntax is only legal in a query that also has an
        /// <c>ORDER BY</c> — <b>true on SQL Server alone</b>, where <c>OFFSET</c>/<c>FETCH</c> is defined as
        /// part of the sort clause.
        /// </summary>
        /// <remarks>
        /// TASK-278, in the family of <see cref="SupportsTransactionalDdl"/>,
        /// <see cref="FoldsUnquotedIdentifiers"/> and <c>SupportsPartialIndexes</c>: stated once, consulted
        /// by the one producer that needs it (<c>CreateSelectCommand</c>), never re-derived per call site.
        /// <para>
        /// Measured on SQL Server 2022 (16.0.4265.3): <c>FETCH NEXT 1 ROWS ONLY</c> on its own is
        /// <c>Msg 153</c>, and <c>OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY</c> without a sort is <c>Msg 102</c>;
        /// with any <c>ORDER BY</c> — including the placeholder <c>(SELECT NULL)</c> — both are accepted.
        /// SQLite, PostgreSQL and MySQL take <c>LIMIT</c>/<c>OFFSET</c> with no sort at all, which is why
        /// this defaults to false.
        /// </para>
        /// <para>
        /// <b>Where a sort is synthesised, the rows returned are arbitrary — exactly as they already are on
        /// the other three providers for a limited read with no <c>ORDER BY</c>.</b> SQL Server merely
        /// refuses to pretend otherwise. So synthesising it preserves the cross-provider behaviour rather
        /// than inventing one; a caller who cares which rows they get has to pass a sort on every provider.
        /// </para>
        /// </remarks>
        public virtual bool RequiresOrderByForPaging => false;

        /// <summary>
        /// The <c>ORDER BY</c> body used when <see cref="RequiresOrderByForPaging"/> forces a sort onto a
        /// query the caller did not sort. Never emitted where that is false.
        /// </summary>
        protected virtual string PagingPlaceholderOrderBy => "(SELECT NULL)";

        /// <summary>
        /// Builds LIMIT and OFFSET clause
        /// </summary>
        public virtual string? LimitOffsetDefinition(DbCommand command, int? limit = null, int? offset = null)
        {
            if (limit == null && offset == null)
            {
                return null;
            }
            var result = new StringBuilder();
            if (limit == null)
            {
                // TASK-151 (SH-M403): an offset with no limit was dropped, so the read returned page 1. These dialects
                // allow OFFSET only after a LIMIT, so the limit is the dialect's "no limit".
                result.Append(" LIMIT ").Append(UnboundedLimit);
            }
            else
            {
                result.Append(" LIMIT @LIMIT");
                AddParameter(command, "@LIMIT", limit.Value);
            }
            if (offset != null)
            {
                result.Append(" OFFSET @OFFSET");
                AddParameter(command, "@OFFSET", offset.Value);
            }
            return result.ToString();
        }

        /// <summary>
        /// Adds WHERE clause to command
        /// </summary>
        public virtual DbCommand? AddWhere(IEnumerable<Conditions.Condition>? conditions, DbCommand? command)
        {
            if (command == null || conditions == null) return command;
            var sql = ConditionDefinition(conditions, command);
            if (!string.IsNullOrEmpty(sql))
                command.CommandText += " WHERE " + sql;
            return command;
        }

        /// <summary>
        /// True when <paramref name="conditions"/> carries nothing, so a destructive statement built from it
        /// would target every row. Checked by the four destructive funnels **before** they enter
        /// <c>DoCommandWithTransaction</c>.
        /// </summary>
        /// <remarks>
        /// <para><b>Why a pre-check as well as <see cref="AddRequiredWhere"/>.</b> The transaction wrapper
        /// funnels every exception from its command-building callback through <c>InitException</c>, which
        /// re-wraps it in a bare <see cref="Exception"/> — so a refusal thrown from inside would reach the
        /// caller as a generic exception that no <c>catch (WholeTableWriteException)</c> or
        /// <c>catch (InvalidOperationException)</c> can select, i.e. an unhandled 500 for a request-shaped
        /// problem. Refusing before the wrapper keeps the type intact, and avoids opening a connection and
        /// beginning a transaction for a statement that will never run.</para>
        /// <para>An empty collection is the common cause — a null filter, an untranslatable predicate and a
        /// predicate reducing to <c>true</c> all produce one. <b>TASK-137: a NON-empty collection can mean
        /// everything too</b>, when every term reduces away. That case used to render <c>1 = 1</c>, which
        /// satisfied <see cref="AddRequiredWhere"/>'s "something was rendered" test, so
        /// <c>Delete(x =&gt; !empty.Contains(x.Col))</c> reached a whole-table DELETE with the guard's
        /// blessing — measured at 0 of 3 rows left, no exception. It is checked here, and not only at render
        /// time, because a refusal thrown from inside the transaction callback is re-wrapped by
        /// <c>InitException</c> into a bare <see cref="Exception"/> that no
        /// <c>catch (WholeTableWriteException)</c> can select.</para>
        /// <para><see cref="AddRequiredWhere"/> stays as the backstop for a non-empty collection that renders
        /// to nothing for some other reason (e.g. a malformed condition).</para>
        /// </remarks>
        public static bool WouldTargetEveryRow(IEnumerable<Conditions.Condition>? conditions)
        {
            if (conditions == null) return true;
            var terms = conditions as IList<Conditions.Condition> ?? conditions.ToList();
            // Enumerates rather than reading a Count — an empty collection constrains nothing.
            if (terms.Count == 0) return true;
            // Shares ConstantTruth with the renderer, so the guard and the emitted SQL cannot disagree
            // about what "everything" means — including a NOT over an always-false group (TASK-861).
            return IsAlwaysTrueChain(terms);
        }

        /// <summary>
        /// Appends the <c>WHERE</c> clause for a <b>destructive</b> statement, throwing
        /// <see cref="Data.Exceptions.WholeTableWriteException"/> when nothing would be appended.
        /// </summary>
        /// <remarks>
        /// <para><b>SH-H002 — the guard is on the RENDERED clause, not on the condition collection.</b>
        /// <see cref="ConditionDefinition(IEnumerable{Conditions.Condition}, DbCommand)"/> returns
        /// <see cref="string.Empty"/> for a null <i>or</i> empty enumerable, and builds each term through
        /// <c>BuildSingleCondition</c>, which can yield an empty string for a malformed condition — so a
        /// non-empty collection can still produce no <c>WHERE</c>.</para>
        /// <para>A separate method rather than a flag on <see cref="AddWhere"/> because reads share
        /// <c>AddWhere</c> and a null filter on a read legitimately means read-everything.</para>
        /// <para><paramref name="allowAllRows"/> is the explicit opt-in used by <c>DeleteAll</c> /
        /// <c>UpdateAll</c> and by a caller-supplied <c>x =&gt; true</c>. It renders the conditionless
        /// statement — clean SQL, no <c>1 = 1</c> marker, since that pattern is indistinguishable from
        /// <c>' OR 1=1--</c> in a query log and would train operators to ignore a real attack signature.</para>
        /// </remarks>
        public virtual DbCommand? AddRequiredWhere(
            IEnumerable<Conditions.Condition>? conditions,
            DbCommand? command,
            string operation,
            string tableName,
            bool allowAllRows = false)
        {
            if (command == null) return command;

            var sql = ConditionDefinition(conditions, command);
            if (!string.IsNullOrEmpty(sql))
            {
                command.CommandText += " WHERE " + StripTargetTableQualifier(sql, tableName);
                return command;
            }

            if (!allowAllRows)
            {
                throw new Data.Exceptions.WholeTableWriteException(operation, tableName);
            }

            return command;
        }

        /// <summary>
        /// Removes the target table's qualifier from a rendered write clause, so
        /// <c>WHERE Widgets.Name = @p</c> becomes <c>WHERE Name = @p</c>.
        /// <para>
        /// TASK-216, the write half of TASK-211. <c>DataBase.ResolveColumnName(…, withTableName: true)</c>
        /// qualifies every condition name, and a write quotes its target table — so on PostgreSQL, the one
        /// supported provider that case-folds an unquoted identifier, the bare qualifier folds and matches
        /// nothing. Measured on 16.4: <c>DELETE FROM "FwPeople" WHERE FwPeople.Name = $1</c> →
        /// <c>ERROR: missing FROM-clause entry for table "fwpeople"</c>, i.e. every filtered
        /// <c>Delete</c>/<c>Update</c> on a PascalCase entity failed.
        /// </para>
        /// <para>
        /// <b>Stripped rather than quoted, and stripped rather than aliased.</b> A write targets exactly one
        /// table, so a qualifier carries no information there and a bare column cannot be ambiguous.
        /// Quoting it would make the write path the only place a *qualifier* is quoted, while a read
        /// resolves its qualifiers against a **bare alias** (<see cref="SelectTableReference"/>) — two
        /// conventions for one thing, which is the shape this family of defects keeps arriving in. The
        /// alias itself does not port: MSSql rejects <c>DELETE FROM t AS a</c>. Stripping keeps one
        /// invariant — <i>a qualifier is only ever emitted where a bare alias introduces it</i> — and is
        /// provider-independent.
        /// </para>
        /// <para>
        /// Text-level on purpose. The qualifier can arrive <b>function-wrapped</b> — <c>LOWER(T.Col)</c>,
        /// <c>COALESCE(T.A, T.B)</c>, and the <c>.Date</c> rewrite's <c>(T.Seen &gt;= @a AND T.Seen &lt; @b)</c>
        /// — all measured on the same server, so rewriting condition names one at a time would miss exactly
        /// the shapes a partial fix always misses. Operating on the rendered clause also means the caller's
        /// <c>Condition</c> objects are never mutated (CR-M168 / TASK-113: this file has been bitten three
        /// times by writing to a caller-owned object).
        /// </para>
        /// <para>
        /// Safe against parameter names: <c>SqlBuilderContext.GenerateParameterName</c> sanitizes with
        /// <c>[^a-zA-Z0-9_]</c>, so a parameter built from <c>Widgets.Name</c> is <c>@WHEREWidgetsName0_0</c>
        /// and contains no <c>Widgets.</c> to strip. The left-edge guard stops a *different* table whose name
        /// ends with the target's from being corrupted — with target <c>Person</c>, <c>MyPerson.Col</c> must
        /// not become <c>MyCol</c>.
        /// </para>
        /// </summary>
        protected virtual string StripTargetTableQualifier(string sql, string? tableName)
        {
            if (string.IsNullOrEmpty(sql) || string.IsNullOrEmpty(tableName)) return sql;
            var pattern = @"(?<![A-Za-z0-9_.""])" + System.Text.RegularExpressions.Regex.Escape(tableName!) + @"\.";
            return System.Text.RegularExpressions.Regex.Replace(sql, pattern, string.Empty);
        }

        /// <summary>
        /// TASK-1168 (the user's decision): builds the SELECT for <typeparamref name="T"/>'s table, ordered by
        /// <paramref name="orderBy"/>, whose properties are resolved against the table's metadata (rule 15). An unmapped
        /// property is refused. It replaces the public overloads that took names, fields and ORDER BY keys as SQL text, now
        /// protected (rule 34: contained by the API's shape, not by a validator).
        /// </summary>
        public DbCommand CreateSelectCommand<T>(DbCommand command, IEnumerable<Conditions.Condition>? conditions = null,
            Birko.Data.Stores.OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
        {
            ArgumentNullException.ThrowIfNull(command);
            var table = LoadUsableTable(typeof(T));
            var terms = conditions?.ToList();
            RequireUsableStatementColumns(new[] { table.Name }, null, terms); // TASK-891: the conditions' columns, too
            var fields = new Dictionary<int, string>();
            var i = 0;
            foreach (var kvp in table.GetSelectFields(true))
            {
                fields.Add(i++, kvp.Value);
            }
            var orderFields = ExactOrderFields(new[] { table }, orderBy?.ToDictionary());
            return CreateSelectCommand(command, new[] { table.Name }, fields, terms, orderFields, limit, offset);
        }

        /// <summary>
        /// Creates a SELECT command with conditions, order, limit and offset.
        /// </summary>
        protected virtual DbCommand CreateSelectCommand(DbCommand command, IEnumerable<string> tableNames, IDictionary<int, string> fields, IEnumerable<Conditions.Condition>? conditions = null, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            return CreateSelectCommand(command, tableNames, fields, null, conditions, null, orderFields, limit, offset);
        }

        /// <summary>
        /// Returns the SQL aggregate function name for the given aggregate function.
        /// Shared by store-level and view-level aggregation.
        /// </summary>
        public static string GetSqlFunctionName(Birko.Data.Stores.AggregateFunction function)
        {
            return function switch
            {
                Birko.Data.Stores.AggregateFunction.Count => "COUNT",
                Birko.Data.Stores.AggregateFunction.Sum => "SUM",
                Birko.Data.Stores.AggregateFunction.Avg => "AVG",
                Birko.Data.Stores.AggregateFunction.Min => "MIN",
                Birko.Data.Stores.AggregateFunction.Max => "MAX",
                _ => throw new NotSupportedException($"Aggregate function {function} is not supported")
            };
        }

        /// <summary>
        /// Resolves an aggregate query's property name (or its column name) to the SQL column, or refuses it.
        /// <para>TASK-706 (SH-T696-01): a name that matched no property used to be returned as written, so a caller's
        /// group-by field, aggregate source or time column reached the SQL text as SQL (measured on SQLite:
        /// <c>SUM(length(Name))</c> ran). The metadata lookup is the whitelist (rule 15).</para>
        /// </summary>
        protected static string ResolveSqlName(IEnumerable<Birko.Data.SQL.Fields.AbstractField> fields, string propertyName, string role)
            => ResolveAggregateField(fields, propertyName, role).Name;

        /// <summary>The mapped field an aggregate query's name resolves to (<see cref="ResolveSqlName"/>), or a refusal.</summary>
        private static Birko.Data.SQL.Fields.AbstractField ResolveAggregateField(IEnumerable<Birko.Data.SQL.Fields.AbstractField> fields, string propertyName, string role)
        {
            var list = fields as IList<Birko.Data.SQL.Fields.AbstractField> ?? fields.ToList();
            var field = list.FirstOrDefault(f => f.Property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                ?? list.FirstOrDefault(f => f.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase));
            if (field != null)
                return field;

            throw new ArgumentException(
                $"Aggregate {role} '{propertyName}' does not resolve to a column. Name a mapped property or its column.",
                nameof(propertyName));
        }

        /// <summary>
        /// The SELECT expression that puts <paramref name="column"/> into buckets of <paramref name="interval"/>.
        /// <para>TASK-706: only TimescaleDB has <c>time_bucket</c>, which this used to emit on every provider (measured on
        /// SQLite: "no such function: time_bucket"). A provider without a bucket function refuses (rule 41); the
        /// in-memory aggregation (<c>AggregateHelper</c>) buckets any store's rows.</para>
        /// </summary>
        protected virtual string TimeBucketExpression(TimeSpan interval, string column)
            => throw new NotSupportedException(
                $"{GetType().Name} has no time bucket function: an aggregate time bucket needs TimescaleDB (time_bucket). "
                + "Aggregate in the application (AggregateHelper) on other providers.");

        /// <summary>
        /// An interval as a PostgreSQL interval literal of whole and fractional seconds. Made only of the parsed
        /// number, so no caller text reaches the SQL (TASK-706); exact, where the old "N hours" truncated 90 minutes.
        /// </summary>
        protected static string IntervalSecondsLiteral(TimeSpan interval)
            => $"INTERVAL '{interval.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} seconds'";

        /// <summary>
        /// Builds SELECT and GROUP BY field dictionaries for an aggregation query, and the reader of one result row.
        /// Shared by sync and async aggregate connectors to avoid duplicating query-building logic.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-892: a row answers what <c>AggregateHelper</c> answers, the in-memory aggregation every other store matches
        /// (TASK-876, TASK-878). Measured before, on SQLite, PostgreSQL, MySQL and SQL Server: SQL Server averaged an integral
        /// column in its own type (the AVG of 1, 1 and 2 was 1, silently), SQLite summed and averaged a decimal as a REAL,
        /// every server averaged a decimal to its own scale, and each value came back in whatever type the provider answered
        /// (a COUNT as a long, a SUM of an int as a long or a decimal, SQLite's decimal and DateTime as text). PostgreSQL also
        /// named a group-by column by its folded name (<c>kind</c>), so <c>GetValue("Kind")</c> found nothing.
        /// </para>
        /// <para>
        /// Each aggregate is rendered by the provider's <see cref="Conditions.SqlValueFragmentDialect.Aggregate"/>, the producer
        /// a view's aggregate renders by, and read by <see cref="Birko.Data.SQL.Fields.AggregateValue.Convert"/>, the rule a
        /// view reads by, into <see cref="Birko.Data.Stores.AggregateMath.ResultType"/>. A group key and a non-numeric MIN /
        /// MAX are read by their column's own reader, as a row of the table is. An average the provider cannot compute as C#
        /// does in one column (a decimal on a server) is read as its SUM and COUNT and divided here, as LINQ divides it; it is
        /// ordered by the server's own AVG. A SUM over no values is 0 (TASK-886), as <c>AggregateHelper</c> answers.
        /// </para>
        /// <para>
        /// TASK-909: an ORDER BY key that is a string group-by column or a string MIN / MAX is rendered through
        /// <see cref="Conditions.SqlValueFragmentDialect.OrdinalOrderTerms"/>, so the rows are in Ordinal order, NULL first, before
        /// the server pages them; another <see cref="Birko.Data.Stores.AggregateQuery{T}.StringComparison"/> is refused by name.
        /// </para>
        /// <para>
        /// TASK-911: a string group-by field is grouped by <see cref="Conditions.SqlValueFragmentDialect.OrdinalGroupTerms"/> (the
        /// column and its exact form), so the groups are exactly <c>AggregateHelper</c>'s whatever the column's collation
        /// merges (measured before: SQL Server grouped 16 distinct keys into 12, MySQL into 14), and each group answers its own
        /// key text. <c>groupFields</c> is keyed by its own position, no longer by the SELECT ordinal.
        /// </para>
        /// </remarks>
        protected (Dictionary<int, string> fields, Dictionary<int, string> groupFields, IEnumerable<Conditions.Condition>? conditions, IDictionary<string, bool>? orderFields, Func<DbDataReader, Birko.Data.Stores.AggregateResult> read) BuildAggregateQueryParts<T>(
            Type type,
            Birko.Data.Stores.AggregateQuery<T> query)
            where T : Models.AbstractModel
        {
            // TASK-886: nothing to select was a syntax error on SQLite, MySQL and SQL Server, and a row of no columns per row
            // on PostgreSQL.
            query.ThrowIfNothingToAggregate();
            var fields = new Dictionary<int, string>();
            var groupFields = new Dictionary<int, string>();
            var readers = new List<Action<DbDataReader, Dictionary<string, object?>>>();
            int idx = 0;
            var dialect = FragmentDialect;

            var allFields = DataBase.LoadFields(type).ToList();
            // What an ORDER BY key may name: a group-by field (property or column), an aggregate alias, the bucket.
            var orderable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // TASK-909: the ORDER BY sql that orders a string (a string group-by column, a string MIN / MAX), with what it is for a refusal.
            var stringOrder = new Dictionary<string, (string Operand, string Role)>(StringComparer.Ordinal);
            // TASK-912: the ORDER BY sql of every other key that can be NULL, with the operand its IS NULL tests.
            var nullableOrder = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var groupBy in query.GroupByFields)
            {
                var field = ResolveAggregateField(allFields, groupBy, "group-by field");
                var sqlName = field.Name;
                fields[idx] = sqlName;
                orderable[groupBy] = sqlName;
                orderable[sqlName] = sqlName;
                // TASK-913: a char key is stored as text too, and followed the collation (SQL Server merged 'a' with 'A', measured).
                var keyType = Nullable.GetUnderlyingType(field.Property.PropertyType) ?? field.Property.PropertyType;
                if (keyType == typeof(string) || keyType == typeof(char))
                {
                    stringOrder[sqlName] = (sqlName, $"group-by field '{groupBy}'");
                    // TASK-911: grouped into exactly C#'s groups, by the column and its exact form.
                    foreach (var term in dialect.OrdinalGroupTerms(sqlName)) groupFields[groupFields.Count] = term;
                }
                else
                {
                    groupFields[groupFields.Count] = sqlName;
                    if (!field.Property.PropertyType.IsValueType || Nullable.GetUnderlyingType(field.Property.PropertyType) != null)
                        nullableOrder[sqlName] = sqlName;   // TASK-912
                }
                var ordinal = idx;
                var readKey = ColumnValueReader(field);
                readers.Add((reader, row) => row[groupBy] = readKey(reader, ordinal));
                idx++;
            }

            if (!string.IsNullOrEmpty(query.TimeBucketInterval) || !string.IsNullOrEmpty(query.TimeColumn))
            {
                // As AggregateHelper does: one without the other, or an interval that does not parse, is refused. An
                // unparseable interval used to go into time_bucket('…') as written (measured live on TimescaleDB).
                if (string.IsNullOrEmpty(query.TimeBucketInterval) || string.IsNullOrEmpty(query.TimeColumn))
                    throw new ArgumentException("Time bucketing needs both TimeBucketInterval and TimeColumn.", nameof(query));
                var interval = Birko.Data.Stores.TimeIntervalParser.Parse(query.TimeBucketInterval);
                if (interval <= TimeSpan.Zero)
                    throw Birko.Data.Stores.TimeIntervalParser.Refusal(query.TimeBucketInterval, nameof(query));   // TASK-913
                var timeCol = ResolveSqlName(allFields, query.TimeColumn, "time column");
                fields[idx] = $"{TimeBucketExpression(interval, timeCol)} AS bucket_time";
                groupFields[groupFields.Count] = "bucket_time";
                orderable["bucket_time"] = "bucket_time";
                var ordinal = idx;
                readers.Add((reader, row) => row["bucket_time"] = reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal));
                idx++;
            }

            foreach (var agg in query.Aggregates)
            {
                var alias = agg.ResolvedAlias;
                var target = $"aggregate '{alias}'";
                var ordinal = idx;
                if (agg.Function == Birko.Data.Stores.AggregateFunction.Count)
                {
                    fields[idx++] = $"COUNT(*) AS {QuoteIdentifier(alias)}";
                    orderable[alias] = QuoteIdentifier(alias);
                    readers.Add((reader, row) => row[alias] = Birko.Data.SQL.Fields.AggregateValue.Convert(
                        reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal), typeof(int), "COUNT(*)", target));
                    continue;
                }

                var field = ResolveAggregateField(allFields, agg.SourcePropertyName, "source");
                var source = field.Property.PropertyType;
                var result = Birko.Data.Stores.AggregateMath.ResultType(agg.Function, source);
                if (agg.Function == Birko.Data.Stores.AggregateFunction.Avg && !dialect.HasExactAverage(source, result))
                {
                    // A decimal average on a server: its SUM and COUNT, divided as LINQ divides them.
                    var sum = dialect.Sum(field.Name, Nullable.GetUnderlyingType(source) ?? source);
                    fields[idx++] = sum;
                    fields[idx++] = $"COUNT({field.Name})";
                    orderable[alias] = $"AVG({field.Name})";
                    nullableOrder[$"AVG({field.Name})"] = $"AVG({field.Name})";   // TASK-912: NULL over no value
                    readers.Add((reader, row) => row[alias] = ExactAverage(reader, ordinal, sum, target));
                    continue;
                }

                var sql = dialect.Aggregate(agg.Function, field.Name, source, result, query.StringComparison);   // TASK-907
                fields[idx++] = $"{sql} AS {QuoteIdentifier(alias)}";
                orderable[alias] = QuoteIdentifier(alias);
                nullableOrder[QuoteIdentifier(alias)] = sql;   // TASK-912: a SUM / AVG / MIN / MAX is NULL over no value
                if (!Birko.Data.SQL.Fields.AggregateValue.IsNumeric(result))
                {
                    if (result == typeof(string)) stringOrder[QuoteIdentifier(alias)] = (sql, $"aggregate '{alias}'");   // TASK-909
                    // A MIN / MAX of a string, a date, an enum: the column's own type, read as the column is read.
                    var readValue = ColumnValueReader(field);
                    readers.Add((reader, row) => row[alias] = readValue(reader, ordinal));
                    continue;
                }
                var declared = typeof(Nullable<>).MakeGenericType(result);
                readers.Add((reader, row) => row[alias] = Birko.Data.SQL.Fields.AggregateValue.Convert(
                    reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal), declared, sql, target));
            }

            // TASK-706: SelectAggregate passed query.OrderBy to CreateSelectCommand as written, the ORDER BY sink TASK-110
            // closed for ordinary reads (measured: ORDER BY random() ran). Each key is resolved here or refused.
            Dictionary<string, bool>? orderFields = null;
            if (query.OrderBy != null && query.OrderBy.Count > 0)
            {
                orderFields = new Dictionary<string, bool>(query.OrderBy.Count);
                foreach (var kvp in query.OrderBy)
                {
                    if (!orderable.TryGetValue(kvp.Key, out var sql))
                        throw new ArgumentException(
                            $"Aggregate ORDER BY key '{kvp.Key}' is neither a group-by field, an aggregate alias nor bucket_time.",
                            nameof(query));
                    if (stringOrder.TryGetValue(sql, out var ordered))
                    {
                        // TASK-909: a string key orders in the query's comparison; the server can only be made to order Ordinal.
                        if (query.StringComparison != StringComparison.Ordinal)
                            throw Birko.Data.Stores.AggregateMath.StringRowOrderNotSupported("SQL aggregate", ordered.Role, query.StringComparison);
                        foreach (var term in dialect.OrdinalOrderTerms(ordered.Operand, ordered.Role)) orderFields[term] = kvp.Value;
                        continue;
                    }
                    // TASK-912: C# puts NULL first ascending; PostgreSQL put it last for every key but a string (measured).
                    if (nullableOrder.TryGetValue(sql, out var nullOperand))
                    {
                        foreach (var term in dialect.NullFirstOrderTerms(sql, nullOperand)) orderFields[term] = kvp.Value;
                        continue;
                    }
                    orderFields[sql] = kvp.Value;
                }
            }

            var conditions = query.Filter != null
                ? DataBase.ParseConditionExpression(query.Filter as System.Linq.Expressions.LambdaExpression)
                : null;

            return (fields, groupFields, conditions, orderFields, reader =>
            {
                var row = new Dictionary<string, object?>();
                foreach (var read in readers) read(reader, row);
                return new Birko.Data.Stores.AggregateResult(row);
            });
        }

        /// <summary>
        /// The decimal average LINQ computes, from the SUM at <paramref name="ordinal"/> and the COUNT after it: the sum divided
        /// by the count in C#'s decimal; null over no values.
        /// </summary>
        private static object? ExactAverage(DbDataReader reader, int ordinal, string sum, string target)
        {
            var count = (long)Birko.Data.SQL.Fields.AggregateValue.Convert(reader.GetValue(ordinal + 1), typeof(long), "COUNT", target)!;
            if (count == 0) return null;
            var total = (decimal)Birko.Data.SQL.Fields.AggregateValue.Convert(reader.GetValue(ordinal), typeof(decimal), sum, target)!;
            return total / count;
        }

        /// <summary>
        /// Reads the value at an ordinal the way <paramref name="field"/> reads its column into an entity, into a value of the
        /// field's property type: SQLite's text dates and Guids, an enum, a UTC column's kind (TASK-892). NULL is null.
        /// </summary>
        private static Func<DbDataReader, int, object?> ColumnValueReader(Birko.Data.SQL.Fields.AbstractField field)
        {
            var holderType = typeof(ColumnValueHolder<>).MakeGenericType(field.Property.PropertyType);
            var holderProperty = holderType.GetProperty(nameof(ColumnValueHolder<int>.Value))!;
            var reader = field.ReadingInto(holderProperty);
            return (dataReader, ordinal) =>
            {
                if (dataReader.IsDBNull(ordinal)) return null;
                var holder = Activator.CreateInstance(holderType)!;
                reader.Read(holder, dataReader, ordinal);
                return holderProperty.GetValue(holder);
            };
        }

        private sealed class ColumnValueHolder<TValue>
        {
            public TValue Value { get; set; } = default!;
        }

        /// <summary>
        /// A table name that can carry a bare SQL alias: a plain identifier, nothing needing quotes.
        /// Anchored <c>\A…\z</c> rather than <c>^…$</c> because .NET's <c>$</c> also matches before a
        /// trailing newline (the same anchoring rule as <c>ValidateRuleFieldIdentifier</c>).
        /// </summary>
        private static readonly System.Text.RegularExpressions.Regex PlainTableIdentifier =
            new(@"\A[A-Za-z_][A-Za-z0-9_]*\z", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>
        /// The token a SELECT's <c>FROM</c> / <c>JOIN</c> emits for a table: the <b>quoted</b> table name
        /// followed by a <b>bare</b> alias equal to that name.
        /// <para>
        /// TASK-211. Every read this connector builds qualifies its columns — <c>Table.Column</c> from
        /// <see cref="Birko.Data.SQL.Tables.Table.GetSelectFields"/> for the projection, from
        /// <c>DataBase.ResolveColumnName(…, withTableName: true)</c> for the <c>WHERE</c>, and the same
        /// again for <c>GROUP BY</c>, <c>ORDER BY</c> and a join's <c>ON</c>. Those qualifiers are emitted
        /// bare, while the <c>FROM</c> quoted its table — and on PostgreSQL, the one supported provider that
        /// case-folds an unquoted identifier, a bare <c>OfPersons</c> folds to <c>ofpersons</c> and does not
        /// match the quoted relation. Measured on 16.4: <c>SELECT OfPersons.Name FROM "OfPersons"</c> →
        /// <c>ERROR: missing FROM-clause entry for table "ofpersons"</c>, which this layer then swallowed
        /// into an empty result. So <b>every read of every PascalCase-named entity returned zero rows</b>,
        /// silently — reads, not just the views the defect was filed against.
        /// </para>
        /// <para>
        /// The alias is what makes the fix total. Quoting each qualifier instead would mean teaching every
        /// producer of a qualified name — including the ones that wrap it, <c>LOWER(T.Col)</c>,
        /// <c>COALESCE</c>, the <c>.Date</c> rewrite — and a producer missed is the identical silent empty
        /// result, which is precisely how this survived. Aliasing is one site and correct by construction:
        /// the alias folds exactly as the qualifiers do. It also keeps
        /// <c>DataBase.ParseConditionExpression</c> provider-independent, which the alternative would not.
        /// </para>
        /// <para>
        /// Quoting the alias would defeat it — a quoted alias is case-sensitive again and the bare
        /// qualifiers would stop matching. That is consistent with, not a departure from, § Conventions'
        /// <i>quote tables, never quote columns</i>: the relation is still addressed quoted, and the alias
        /// is the bare name every column reference already resolves against.
        /// </para>
        /// <para>
        /// A name that cannot take a bare alias (quoted-only: spaces, punctuation, a reserved word) is
        /// emitted unaliased, exactly as before. That is not a gap — such a table already cannot be read
        /// through a qualified SELECT on any provider (measured on PostgreSQL: <c>SELECT Order.Guid FROM
        /// "Order"</c> is <c>syntax error at or near "."</c> with or without an alias) — and it keeps the
        /// change away from the one shape it is not about, an unqualified <c>SELECT COUNT(*)</c>, which
        /// works today for such a table and must keep working.
        /// </para>
        /// </summary>
        protected virtual string SelectTableReference(string table)
        {
            // The alias is emitted BARE and unescaped, so it is gated on a strict identifier pattern —
            // anything else gets the quoted name only. That is what keeps § Conventions' rule that an
            // identifier reaching interpolated SQL is never caller text validated loosely: a name that is
            // not a plain identifier cannot reach the statement unquoted.
            // TASK-272: the RELATION may be schema-qualified or prefixed; the alias stays the bare logical name, which is
            // what every column qualifier names (rule 18, TASK-211).
            var quoted = TableIdentifier(table);
            return PlainTableIdentifier.IsMatch(table)
                ? quoted + " AS " + table
                : quoted;
        }

        /// <summary>
        /// Creates a SELECT command with joins, conditions, grouping, order, limit and offset.
        /// </summary>
        protected virtual DbCommand CreateSelectCommand(DbCommand command, IEnumerable<string> tableNames, IDictionary<int, string> fields, IEnumerable<Conditions.Join>? joinconditions = null, IEnumerable<Conditions.Condition>? conditions = null, IDictionary<int, string>? groupFields = null, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            command.CommandText = "SELECT " + string.Join(", ", fields.Values) + " FROM ";

            Dictionary<string, List<Conditions.Join>> joins = new();
            if (joinconditions != null && joinconditions.Any())
            {
                string? prevleft = null;
                string? prevright = null;
                foreach (var join in joinconditions)
                {
                    if (!string.IsNullOrEmpty(prevleft) && !string.IsNullOrEmpty(prevright) && !joins.ContainsKey(join.Left) && prevright == join.Left && joins.ContainsKey(prevleft))
                    {
                        joins[prevleft].Add(join);
                    }
                    else
                    {
                        if (!joins.ContainsKey(join.Left))
                        {
                            joins.Add(join.Left, new List<Conditions.Join>());
                        }
                        joins[join.Left].Add(join);
                        prevleft = join.Left;
                    }
                    prevright = join.Right;
                }
            }

            int i = 0;
            foreach (var table in tableNames.Distinct())
            {
                if (i > 0)
                {
                    command.CommandText += ", ";
                }
                command.CommandText += SelectTableReference(table);
                if (joins != null && joins.ContainsKey(table))
                {
                    var joingroups = joins[table].GroupBy(x => new { x.Right, x.JoinType }).ToDictionary(x => x.Key, x => x.SelectMany(y => y.Conditions ?? Enumerable.Empty<Conditions.Condition>()).Where(z => z != null));
                    foreach (var joingroup in joingroups)
                    {
                        // TASK-626: every group is rendered, and Join.Keyword refuses a type its conditions contradict.
                        command.CommandText += Conditions.Join.Keyword(joingroup.Key.JoinType, joingroup.Value.Any(), table, joingroup.Key.Right);
                        command.CommandText += SelectTableReference(joingroup.Key.Right);
                        if (joingroup.Value.Any())
                        {
                            command.CommandText += " ON (";
                            command.CommandText += ConditionDefinition(joingroup.Value, command);
                            command.CommandText += ")";
                        }
                    }
                }
                i++;
            }
            AddWhere(conditions, command);
            if (groupFields != null && groupFields.Any())
            {
                command.CommandText += " GROUP BY " + string.Join(", ", groupFields.Values);
            }
            if (orderFields != null && orderFields.Any())
            {
                command.CommandText += " ORDER BY " + string.Join(", ", orderFields.Select(kvp => string.Format("{0} {1}", kvp.Key, kvp.Value ? "DESC" : "ASC")));
            }
            else if ((limit != null || offset != null) && RequiresOrderByForPaging)
            {
                // TASK-278 — SQL Server defines OFFSET/FETCH as part of the sort clause, so a limited read
                // with no ORDER BY is a syntax error there (Msg 153 / Msg 102, measured). The sort is
                // synthesised HERE rather than inside LimitOffsetDefinition because this is the only place
                // that knows whether the caller supplied one — and adding that knowledge to the emitter's
                // signature would silently orphan any existing override of it.
                command.CommandText += " ORDER BY " + PagingPlaceholderOrderBy;
            }
            if (limit != null || offset != null)
            {
                command.CommandText += LimitOffsetDefinition(command, limit, offset) ?? string.Empty;
            }
            return command;
        }
    }
}
