using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using Microsoft.Data.Sqlite;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Conditions;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Fields;
using SqLiteSettings = Birko.Data.SQL.SqLite.Stores.SqLiteSettings;
using PasswordSettings = Birko.Configuration.PasswordSettings;

namespace Birko.Data.SQL.Connectors
{
    public partial class SqLiteConnector : AbstractAsyncConnector
    {
        public SqLiteConnector(Birko.Configuration.PasswordSettings settings) : base(settings)
        {
        }

        /// <summary>
        /// TASK-833: SQLITE_MAX_VARIABLE_NUMBER, 32766 since SQLite 3.32; Microsoft.Data.Sqlite 10.x bundles a later
        /// SQLite. <c>Task833InListChunkingTests</c> pins it against <c>sqlite3_limit(handle, SQLITE_LIMIT_VARIABLE_NUMBER, -1)</c>.
        /// </summary>
        public override int MaxCommandParameters => 32766;

        /// <summary>
        /// TASK-305: SQLITE_BUSY (5) and SQLITE_LOCKED (6) — the statement could not take its lock and did not run, and
        /// a bulk write in the connector's own transaction is rolled back before the retry (CR-M144).
        /// </summary>
        public override bool IsNotAppliedException(Exception ex)
            => ex is SqliteException { SqliteErrorCode: 5 or 6 };

        /// <inheritdoc />
        /// <remarks>
        /// The wait is the connection's <c>DefaultTimeout</c> (no command sets its own): <see cref="SqLiteSettings.CommandTimeout"/>,
        /// or Microsoft.Data.Sqlite's 30 s on plain settings. 0 means it waits forever, so a busy error can only be an early
        /// one (a WAL snapshot conflict, which skips the busy handler) and stays retryable.
        /// </remarks>
        public override bool WaitedOutLockTimeout(Exception ex, TimeSpan elapsed)
        {
            if (!IsNotAppliedException(ex)) return false;
            var seconds = _settings is SqLiteSettings sqlite ? sqlite.CommandTimeout : DefaultBusyTimeoutSeconds;
            return seconds > 0 && elapsed >= TimeSpan.FromSeconds(seconds);
        }

        /// <summary>Microsoft.Data.Sqlite's <c>DefaultTimeout</c> when the connection string sets none.</summary>
        private const int DefaultBusyTimeoutSeconds = 30;

        /// <summary>
        /// Detects SQLite transient errors: database busy (5), table locked (6).
        /// </summary>
        public override bool IsTransientException(Exception ex)
        {
            if (base.IsTransientException(ex)) return true;
            if (ex is SqliteException sqliteEx)
            {
                switch (sqliteEx.SqliteErrorCode)
                {
                    case 5:   // SQLITE_BUSY — database is locked
                    case 6:   // SQLITE_LOCKED — table in the database is locked
                        return true;
                }
            }
            return false;
        }

        /// <inheritdoc />
        public override bool IsUniqueViolationException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is SqliteException sqliteEx)
                    return sqliteEx.SqliteErrorCode == 19  // SQLITE_CONSTRAINT
                        && (sqliteEx.SqliteExtendedErrorCode == 2067 || sqliteEx.SqliteExtendedErrorCode == 1555); // _UNIQUE, _PRIMARYKEY
            }
            return false;
        }

        /// <remarks>
        /// TASK-277 — this used to answer a missing table with <c>DoInit()</c> and a <b>return</b>, so a
        /// write against a table that does not exist reported success and lost the row. The decision now
        /// lives in <c>AbstractConnector.EnsureSchemaAndReport</c>, shared by all four providers, which
        /// ensures the schema and then reports the failure.
        /// <para>
        /// The typed <c>SqliteException</c> + <c>SqliteErrorCode == 1</c> test that used to be inline is
        /// dropped in favour of <c>IsMissingTableException</c> — SQLite's wording ("no such table") is what
        /// the base classifier already matches, and one classifier means the reader and this handler cannot
        /// disagree about what a missing table is (TASK-211's rule).
        /// </para>
        /// </remarks>
        protected override void ReportCommandException(Exception ex, string? commandText)
            => EnsureSchemaAndReport(ex, commandText);

        public string? Path
        {
            get
            {
                return (!string.IsNullOrEmpty(_settings?.Location) && !string.IsNullOrEmpty(_settings?.Name))
                    ? System.IO.Path.Combine(_settings.Location, _settings.Name)
                    : null;
            }
        }

        // TASK-296 — 0 until the journal mode has been applied for this database, 1 after.
        //
        // Once per CONNECTOR, which is once per database per process: DataBase.GetConnector caches per
        // (type, settings id). That is enough because journal_mode is PERSISTENT IN THE FILE — SQLite
        // stores it in the header, so a later connection inherits it without being told.
        private int _journalModeApplied;

        /// <summary>
        /// The journal mode SQLite reported after this connector tried to apply
        /// <c>SqLiteSettings.JournalMode</c> — or null if it has not run yet, or was switched off.
        /// </summary>
        /// <remarks>
        /// ⚠ <b>Read this rather than assuming the setting took.</b> WAL needs shared memory and does not
        /// engage on most network filesystems or for an in-memory database; SQLite reports the mode that
        /// is actually in force rather than failing, so this is the only way to know. See
        /// <see cref="JournalModeFailure"/> for the case where the attempt threw instead.
        /// </remarks>
        public string? JournalModeInEffect { get; private set; }

        /// <summary>
        /// The exception from applying the journal mode, if it threw. Null in the normal case.
        /// </summary>
        /// <remarks>
        /// Recorded rather than thrown, deliberately, and on the same "swallowed means recorded" terms as
        /// <c>IndexCreationFailures</c> (TASK-204) and <c>SubscriberFailures</c> (TASK-289): a journal mode
        /// is an optimisation and a concurrency property, not the caller's operation, so a database that
        /// cannot take WAL must still be usable. What must not happen is that the failure is invisible.
        /// </remarks>
        public Exception? JournalModeFailure { get; private set; }

        /// <summary>
        /// The journal modes this seam can actually deliver: <c>WAL</c> and <c>DELETE</c>. The value is
        /// interpolated into <c>PRAGMA journal_mode=…</c>, which takes no parameter, so this whitelist
        /// <b>is</b> the containment.
        /// </summary>
        /// <remarks>
        /// <para>
        /// § Conventions' identifier family, at a fourth kind of sink: a bare keyword in statement
        /// position. Nothing quotes it, so escaping contains nothing and refusal is the only mechanism
        /// left — exactly TASK-255's reasoning for a bare column identifier. A closed set is right here
        /// where it was wrong in TASK-260, because the engine's own grammar is closed.
        /// </para>
        /// <para>
        /// ⚠ <b>Two values rather than SQLite's six, and that is a measurement rather than caution.</b>
        /// A journal mode is persistent in the database file <b>only for WAL</b>; the rollback modes are
        /// a <i>per-connection</i> property. Measured (<c>Which_journal_modes_persist_across_connections</c>):
        /// set <c>TRUNCATE</c>, <c>PERSIST</c>, <c>MEMORY</c> or <c>OFF</c> on one connection and a new
        /// connection reports <c>delete</c>; only <c>WAL</c> comes back as itself. This seam applies the
        /// PRAGMA <b>once, on a connection of its own</b>, so accepting those four would accept a value
        /// and then do nothing — the silent-drop shape § SH-H037 exists to forbid. <c>DELETE</c> is kept
        /// because it is meaningful: it takes a database <i>out</i> of WAL, persistently, and is SQLite's
        /// own default otherwise.
        /// </para>
        /// </remarks>
        private static readonly string[] _journalModes = { "WAL", "DELETE" };

        /// <summary>
        /// Applies <c>SqLiteSettings.JournalMode</c> once for this database. Best effort: a mode that
        /// cannot be set leaves the database on whatever it had.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-296, and it is a <b>correctness</b> fix before a performance one. On the rollback journal
        /// a statement on a pooled <c>sqlite3</c> handle can be answered from a schema image older than a
        /// <c>CREATE TABLE</c> another connection has already committed, so a freshly created table reads
        /// as missing — and since TASK-285 a count of a missing table answers <c>0</c>, so it does so
        /// silently. Measured (TASK-290's storm): rollback journal <b>7 of 7</b> runs affected, 2-9
        /// occurrences each; WAL <b>0 of 5</b>.
        /// </para>
        /// <para>
        /// ⚠ <b>Why not <c>Pooling=False</c>, which also fixes it.</b> It is <b>1.5× slower</b> in the warm
        /// sequential case (2,731 ms against 1,801 ms for 200 write+count+read cycles), while WAL is
        /// <b>5× faster</b> (351 ms). The storm made pooling-off look free — 2.4× faster there — which is
        /// a contention artefact and exactly why the remedy was not chosen on a storm number.
        /// </para>
        /// <para>
        /// It runs on a connection of its own rather than on the caller's, because <c>CreateConnection</c>
        /// returns an <b>unopened</b> connection by contract and callers open it themselves. One extra
        /// open per database per process.
        /// </para>
        /// </remarks>
        private void ApplyJournalMode(string? journalMode, string connectionString)
        {
            if (System.Threading.Interlocked.Exchange(ref _journalModeApplied, 1) != 0)
            {
                return;
            }

            var requested = journalMode?.Trim();
            if (string.IsNullOrEmpty(requested))
            {
                // The full opt-out: emit no PRAGMA at all and leave the file exactly as it is.
                return;
            }

            var mode = Array.Find(_journalModes,
                m => string.Equals(m, requested, StringComparison.OrdinalIgnoreCase));
            if (mode == null)
            {
                JournalModeFailure = new ArgumentException(
                    $"Unsupported SQLite journal mode '{requested}'. Expected one of: "
                    + string.Join(", ", _journalModes)
                    + ". SQLite persists a journal mode in the database file only for WAL — the rollback "
                    + "modes (TRUNCATE, PERSIST, MEMORY, OFF) are per-connection, and this setting is "
                    + "applied once on a connection of its own, so accepting one would silently do "
                    + "nothing. Set SqLiteSettings.JournalMode to null or empty to leave the database's "
                    + "own journal mode untouched.",
                    nameof(SqLiteSettings.JournalMode));
                return;
            }

            try
            {
                using var db = NewConnection(connectionString);
                db.Open();
                using var command = db.CreateCommand();
                command.CommandText = "PRAGMA journal_mode=" + mode;
                JournalModeInEffect = Convert.ToString(command.ExecuteScalar());
            }
            catch (Exception ex)
            {
                // Best effort. A database that cannot take the requested mode is still usable, and the
                // failure is on the record rather than in the caller's face.
                JournalModeFailure = ex;
            }
        }

        public override DbConnection CreateConnection(PasswordSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(Path))
            {
                throw new Exception("No path provided");
            }

            bool init = !System.IO.File.Exists(Path);

            string connectionString;
            if (settings is SqLiteSettings sqliteSettings)
            {
                connectionString = sqliteSettings.GetConnectionString();
                ApplyJournalMode(sqliteSettings.JournalMode, connectionString);
            }
            else
            {
                // Plain PasswordSettings carry no journal mode, so they get the default (TASK-941). Without it the
                // file stayed on the rollback journal and kept TASK-296's stale-schema empty read.
                connectionString = ComposeConnectionString(Path, settings.Password, defaultTimeout: null);
                ApplyJournalMode(SqLiteSettings.DefaultJournalMode, connectionString);
            }

            var connection = NewConnection(connectionString);
            if (init)
            {
                DoInit();
            }
            return connection;
        }

        /// <summary>
        /// TASK-942: the connection <see cref="CreateConnection"/> makes, unpooled. A new <c>sqlite3</c> handle loads the
        /// schema from the file, so it sees a table a pooled handle's stale image misses. That miss happens off WAL: on the
        /// rollback journal a pooled handle cannot re-read the schema while another connection holds the lock, and
        /// reported "no such table" for a table with rows (measured, <c>StaleSchemaReadTests</c>).
        /// </summary>
        public override DbConnection? CreateSchemaFreshConnection(PasswordSettings settings)
        {
            var connection = CreateConnection(settings);
            connection.ConnectionString = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connection.ConnectionString)
            {
                Pooling = false,
            }.ConnectionString;
            return connection;
        }

        /// <summary>
        /// The one producer of a SQLite connection string (TASK-653): <see cref="SqLiteSettings.GetConnectionString"/> and
        /// this connector's plain-settings path compose through it.
        /// </summary>
        /// <remarks>
        /// Composed with <see cref="Microsoft.Data.Sqlite.SqliteConnectionStringBuilder"/>, which quotes a value
        /// containing <c>;</c>, <c>=</c> or a quote. Interpolated, a path containing <c>;Mode=Memory</c> opened an
        /// in-memory database and a password ending <c>;Data Source=…</c> replaced the file (read back through the
        /// builder). An empty password and a null timeout leave their keys out, as before.
        /// </remarks>
        public static string ComposeConnectionString(string? path, string? password, int? defaultTimeout)
        {
            var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder();
            if (path != null) builder.DataSource = path;
            if (!string.IsNullOrEmpty(password)) builder.Password = password;
            if (defaultTimeout.HasValue) builder.DefaultTimeout = defaultTimeout.Value;
            return builder.ConnectionString;
        }

        /// <summary>
        /// The one producer of this connector's connections (TASK-513): every one carries the
        /// <see cref="SqLiteDecimal"/> registrations, because a framework table's <c>decimal</c> column
        /// cannot be ordered or written through a connection without them.
        /// </summary>
        private static SqliteConnection NewConnection(string connectionString)
        {
            var connection = new SqliteConnection(connectionString);
            SqLiteDecimal.Register(connection);
            return connection;
        }

        /// <summary>
        /// TASK-269 — SQLite's column catalogue. <c>pragma_table_info</c> reports the declared type
        /// <b>verbatim</b>, parameters included (<c>DECIMAL(18,2)</c>, not <c>DECIMAL</c>), which is the
        /// whole reason this framework asks a catalogue rather than the reader: measured, a zero-row
        /// <c>SELECT *</c> strips the parameters on this very provider.
        /// </summary>
        /// <remarks>
        /// The table name reaches the statement as a quoted <i>literal</i>, not as an identifier, so it
        /// is escaped with <see cref="SqlLiteral.EscapeLiteral"/> — the sink family § Conventions records
        /// under TASK-253, where the tell is "a quoted literal, not a name".
        /// <para>
        /// TASK-513 — the table's <c>CREATE</c> statement rides along, because a column's collation is part
        /// of what <see cref="ConvertType"/> declares for a decimal and <c>pragma_table_info</c> does not
        /// report it (measured: <c>TEXT</c> for a <c>TEXT COLLATE BIRKO_DECIMAL</c> column). SQLite keeps
        /// <c>sqlite_master.sql</c> current across <c>ALTER TABLE … ADD COLUMN</c>.
        /// </para>
        /// </remarks>
        /// <summary>The reader drift uses for this provider's stored indexes (TASK-622).</summary>
        protected override Birko.Data.SQL.IndexManagement.SqlIndexManager? CreateIndexManager() => new Birko.Data.SQL.SQLite.IndexManagement.SqLiteIndexManager(this);

        /// <inheritdoc />
        public override string? TableExistsSql => "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tableName";

        protected override string? StoredColumnsSql(string tableName)
        {
            var literal = SqlLiteral.EscapeLiteral(PhysicalTable(tableName).Name);
            return string.Format(
                "SELECT p.name, p.type, (SELECT m.sql FROM sqlite_master m WHERE m.type = 'table' AND m.name = '{0}' COLLATE NOCASE) "
                + ", p.\"notnull\" = 0 AS birko_nullable, p.pk > 0 AS birko_primary FROM pragma_table_info('{0}') p", literal);
        }

        /// <summary>
        /// The declared type, plus the column's <c>COLLATE</c> clause when its definition in the table's
        /// <c>CREATE</c> statement carries one — anywhere among the column's own constraints, so a hand-written
        /// <c>TEXT NOT NULL COLLATE …</c> reads the same as the framework's <c>TEXT COLLATE … NOT NULL</c>.
        /// Without it a decimal column created before TASK-513 as plain <c>TEXT</c> would compare clean, and an
        /// <c>ORDER BY</c> on it would sort lexically.
        /// </summary>
        protected override StoredColumn ReadStoredColumn(DbDataReader reader)
        {
            var name = reader.GetString(0);
            var type = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var createSql = reader.IsDBNull(2) ? null : reader.GetString(2);
            var collation = createSql == null ? null : DeclaredCollation(createSql, name, type);
            return new StoredColumn(name, collation == null ? type : WithCollation(type, collation));
        }

        /// <summary>The one producer of a collated type's text, declared (<see cref="DecimalColumnType"/>) and stored.</summary>
        private static string WithCollation(string type, string collation) => type + " COLLATE " + collation;

        internal static string? DeclaredCollation(string createSql, string column, string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            // After the type, the column's other constraints up to its COLLATE: quoted literals, one level of
            // parentheses (DEFAULT (…), CHECK (…)), and bare words. None of them crosses a top-level comma,
            // so the match cannot reach into the next column's definition.
            var pattern = @"(?:^|[(,])\s*[""`\[]?" + System.Text.RegularExpressions.Regex.Escape(column) + @"[""`\]]?\s+"
                + System.Text.RegularExpressions.Regex.Escape(type)
                + @"(?:\s+(?!COLLATE\b)(?:'[^']*'|\([^()]*\)|[^\s,()']+))*?\s+COLLATE\s+[""`\[]?(\w+)";
            var match = System.Text.RegularExpressions.Regex.Match(createSql, pattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
        }

        /// <summary>
        /// Identity: <see cref="ReadStoredColumn"/> already renders <see cref="ConvertType"/>'s vocabulary,
        /// because for a framework-created table the declared type IS what ConvertType emitted.
        /// </summary>
        protected override string RenderStoredType(StoredColumn column) => column.TypeName;

        /// <summary>TASK-513 — the column type every <c>decimal</c> is declared as on SQLite.</summary>
        public static readonly string DecimalColumnType = WithCollation("TEXT", SqLiteDecimal.Collation);

        private static bool IsDecimal(Fields.AbstractField field)
            => field.Type is DbType.Decimal or DbType.VarNumeric or DbType.Currency;

        /// <summary>
        /// TASK-513 — a decimal column adds through <see cref="SqLiteDecimal.AddFunction"/>: SQLite's own
        /// <c>+</c> converts both sides to a double.
        /// <para>
        /// TASK-870 — an integer column's sum is range-checked by <see cref="SqLiteExactFunctions.CheckedIntegerFunction"/>.
        /// Measured: <c>Increment(x =&gt; x.Hits, 1)</c> at <see cref="int.MaxValue"/> stored 2147483648 with no error, and every
        /// later read of the row threw. Now the statement fails and writes nothing, as on the servers and as the
        /// read-modify-save fallback throws <see cref="OverflowException"/>.
        /// </para>
        /// </summary>
        public override string IncrementExpression(Fields.AbstractField field, string column, string parameter)
        {
            if (IsDecimal(field))
                return string.Format("{0}({1}, {2})", SqLiteDecimal.AddFunction, column, parameter);
            var sum = base.IncrementExpression(field, column, parameter);
            var type = field.Property?.PropertyType;
            return type != null && Conditions.SqlConversion.IsIntegral(type) ? SqLiteExactFunctions.CheckedIntegerCall(sum, type) : sum;
        }

        /// <summary>
        /// TASK-515 (the user's decision): a decimal column that declares a precision or a scale stores a value as the servers
        /// store it, rounded half away from zero to the scale and refused past the precision (<see cref="SqLiteDecimal.Fit"/>).
        /// The half not declared is the framework's default, as on the servers (<c>BoundedDecimalType</c>). An undeclared
        /// decimal stays lossless, as on PostgreSQL.
        /// </summary>
        public override object? FitStoredValue(Fields.AbstractField field, object? stored)
            => stored is decimal value && Declared(field) is { } declared
                ? SqLiteDecimal.Fit(value, declared.Precision, declared.Scale, field.Name)
                : stored;

        /// <summary>TASK-515: a computed or incremented value of a declared decimal column, fitted in SQL by <see cref="SqLiteDecimal.FitFunction"/>.</summary>
        public override string FitStoredExpression(Fields.AbstractField field, string sql)
            => Declared(field) is { } declared
                ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}({1}, {2}, {3})", SqLiteDecimal.FitFunction, sql, declared.Precision, declared.Scale)
                : sql;

        private static (int Precision, int Scale)? Declared(Fields.AbstractField field)
            => field is Fields.DecimalField { Precision: not null } or Fields.DecimalField { Scale: not null }
                ? (((Fields.DecimalField)field).Precision ?? DefaultDecimalPrecision, ((Fields.DecimalField)field).Scale ?? DefaultDecimalScale)
                : null;

        /// <summary>TASK-856 — a decimal value fragment in a filter is computed and compared as the column is.</summary>
        protected override Conditions.SqlValueFragmentDialect FragmentDialect => SqLiteValueFragmentDialect.Instance;

        /// <summary>TASK-826 — every step of a computed set through <see cref="SqLiteDecimal"/>'s exact functions.</summary>
        public override string ComputedArithmetic(Birko.Data.Stores.ComputedOperator op, string left, string right)
            => string.Format("{0}({1}, {2})", op switch
            {
                Birko.Data.Stores.ComputedOperator.Add => SqLiteDecimal.AddFunction,
                Birko.Data.Stores.ComputedOperator.Subtract => SqLiteDecimal.SubtractFunction,
                Birko.Data.Stores.ComputedOperator.Multiply => SqLiteDecimal.MultiplyFunction,
                Birko.Data.Stores.ComputedOperator.Divide => SqLiteDecimal.DivideFunction,
                _ => throw new NotSupportedException($"Operator {op} is not supported."),
            }, left, right);

        /// <inheritdoc />
        public override string ComputedRound(string value, int digits, MidpointRounding mode)
            => SqLiteDecimal.RoundCall(value, digits, mode);

        /// <summary>
        /// TASK-513 — a decimal default is the text a decimal parameter binds as (<c>'0.0'</c>), so a
        /// back-filled row is indistinguishable from one written by the store.
        /// </summary>
        public override string DefaultValueLiteral(object value)
            => value is decimal d
                ? "'" + SqLiteDecimal.Format(d) + "'"
                : base.DefaultValueLiteral(value);

        public override string ConvertType(DbType type, AbstractField field)
        {
            // TASK-1094: a [JsonField] is TEXT; SQLite has no JSON type ("not possible to add a new JSON type").
            if (field is JsonColumnField) return "TEXT";
            switch (type)
            {
                case DbType.Decimal:
                case DbType.VarNumeric:
                case DbType.Currency:
                    // TASK-513: REAL and NUMERIC(p,s) are both an 8-byte float on SQLite (see SqLiteDecimal).
                    // Precision and scale are not rendered: SQLite would ignore them exactly as it did on NUMERIC.
                    return DecimalColumnType;
                case DbType.Double:
                    return "REAL";
                case DbType.Boolean:
                case DbType.Date:
                case DbType.DateTime:
                case DbType.Time:
                case DbType.DateTime2:
                case DbType.DateTimeOffset:
                case DbType.Int16:
                case DbType.Int32:
                case DbType.Int64:
                case DbType.UInt16:
                case DbType.UInt32:
                case DbType.UInt64:
                case DbType.SByte:
                case DbType.Byte:
                    return "INTEGER";
                case DbType.Single:
                    // A C# float grouped with the integral types declared an INTEGER column. SQLite's
                    // type affinity masks it for values it cannot losslessly narrow, but the declaration
                    // is still wrong and rounds whole-valued floats to integers. REAL is SQLite's 8-byte
                    // IEEE storage class — the same fix PostgreSQL and MSSql already carry (CR-H087).
                    // Inert until SH-H037 gave `float` a field class; nothing could produce Single before.
                    return "REAL";
                case DbType.Xml:
                case DbType.Object:
                case DbType.Binary:
                    return "BLOB";
                case DbType.Guid:
                case DbType.String:
                case DbType.StringFixedLength:
                case DbType.AnsiString:
                case DbType.AnsiStringFixedLength:
                default:
                    return "TEXT";
            }
        }

        /// <summary>
        /// A statement naming <see cref="SqLiteDecimal.Collation"/> runs only on a connection that called
        /// <see cref="SqLiteDecimal.Register"/> (rule 64, TASK-513): the <c>sqlite3</c> CLI and a raw
        /// <c>SqliteConnection</c> refuse it with "no such collation sequence" (measured, TASK-633).
        /// </summary>
        public override string? StatementRequirement(string sql)
            => sql.Contains(SqLiteDecimal.Collation, StringComparison.Ordinal)
                ? $"Run on a connection that called SqLiteDecimal.Register: the statement names the {SqLiteDecimal.Collation} collation."
                : null;

        public override string FieldDefinition(AbstractField field)
        {
            var result = new StringBuilder();
            if (field != null)
            {
                // TASK-058: SQLite accepts AUTOINCREMENT only as part of an `INTEGER PRIMARY KEY
                // AUTOINCREMENT` column constraint — the keyword is inseparable from an INTEGER primary
                // key, must sit adjacent to PRIMARY KEY, and the declared type must be exactly INTEGER.
                // The previous code appended a bare `AUTOINCREMENT` after any UNIQUE/NOT NULL for ANY
                // autoincrement field, producing invalid DDL: detached from PRIMARY KEY even for a PK
                // column, and — worse — emitted for a NON-primary-key increment field (e.g. a dual-key
                // model with a [PrimaryField] Guid + a separate [IncrementField] Id), which SQLite
                // rejects outright, so CreateTable threw.
                // TASK-303 -- the AUTOINCREMENT form is inline-only by construction: SQLite
                // rejects "INTEGER PRIMARY KEY AUTOINCREMENT" alongside a table-level clause
                // ("table has more than one primary key", measured). CreateTable refuses that
                // combination up front, so reaching here means this is the sole primary.
                if (field.UsesInlinePrimaryConstraint && field.IsAutoincrement)
                {
                    result.Append(field.Name);
                    result.Append(" INTEGER PRIMARY KEY AUTOINCREMENT");
                    return result.ToString();
                }

                result.Append(field.Name);
                result.AppendFormat(" {0}", ConvertType(field.Type, field));
                // TASK-303 -- inline only when this is the ONLY primary field. With more than one,
                // AbstractConnector.CreateTable emits a table-level PRIMARY KEY (a, b) instead;
                // two inline clauses are rejected by every provider (PostgreSQL 42P16, SQLite
                // "more than one primary key").
                if (field.UsesInlinePrimaryConstraint)
                {
                    result.AppendFormat(" PRIMARY KEY");
                }
                // TASK-275 — see AbstractField.UsesInlineUniqueConstraint. TASK-304 (the user's decision): never on a primary
                // field, as the other providers render it. On the only primary it was redundant (PRIMARY KEY is unique; SQLite
                // built a second index for it); on one of several it was a standalone UNIQUE that contradicted the composite
                // key, so AbstractDatabaseModel's [UniqueField] Guid failed the second row of a (Guid, Ts) entity (measured).
                if (field.UsesInlineUniqueConstraint && !field.IsPrimary)
                {
                    result.AppendFormat(" UNIQUE");
                }
                if (field.IsNotNull)
                {
                    result.AppendFormat(" NOT NULL");
                }

                // A non-primary-key [IncrementField] cannot be AUTOINCREMENT in SQLite (no per-column
                // auto-increment outside INTEGER PRIMARY KEY), so it is emitted as a plain column and
                // the caller assigns the value. Providers with real non-PK identity (MSSql IDENTITY,
                // PostgreSQL SERIAL) differ here — documented on the connector.
            }
            return result.ToString();
        }

        /// <inheritdoc />
        protected override object? ConvertParameterValue(object? value)
        {
            // Enums persist as INTEGER (IntegerField) — bind the underlying integral value rather than
            // relying on the provider's own handling of a boxed enum. See NormalizeParameterValue.
            value = base.ConvertParameterValue(value);
            return value is Guid guid ? guid.ToString() : value;
        }

        private object? ConvertFieldValue(AbstractField field, object model)
        {
            var value = JsonText.Unwrap(FitStoredValue(field, field.Write(model))); // TASK-1094: bound directly, not through CreateParameter; TASK-515: fitted
            if (value is Guid guid)
                return guid.ToString();
            return value;
        }

        #region Native Bulk Operations

        public void BulkInsert(Type type, IEnumerable<object> models)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            var fields = table.Fields.Select(f => f.Value).Where(f => !f.IsAutoincrement).ToList();
            if (!fields.Any())
                return;

            // CR-M144: the own-connection path stays wrapped in ExecuteWithRetry so SQLITE_BUSY/SQLITE_LOCKED
            // (flagged transient by the overridden IsTransientException) are retried per the configured
            // RetryPolicy, matching the base RunCommandTransaction. RunBulk keeps that retry when it owns the
            // connection and skips it when participating in a caller's boundary.
            //
            // A bulk write must JOIN an open boundary on this database rather than open a second connection.
            // The sync store publishes its transaction context into AmbientSqlTransaction exactly as the
            // async one does (DataBaseStore.EnterTransactionScope), so before this the sync single-row writes
            // honoured a boundary while sync create-many / update-many / delete-many escaped it — loudly on
            // SQLite, since the second connection cannot take the write lock the boundary already holds.
            RunBulk("BulkInsert into " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqliteConnection)dbConnection;
                var transaction = (SqliteTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var columnNames = string.Join(", ", fields.Select(f => f.Name));
                    var paramNames = string.Join(", ", fields.Select(f => "@INS_" + f.Name.Replace(".", "")));
                    command.CommandText = "INSERT INTO " + TableIdentifier(table.Name)
                        + " (" + columnNames + ") VALUES (" + paramNames + ")";
                    commandText = command.CommandText;

                    foreach (var field in fields)
                    {
                        command.Parameters.AddWithValue("@INS_" + field.Name.Replace(".", ""), DBNull.Value);
                    }

                    foreach (var model in models)
                    {
                        foreach (var field in fields)
                        {
                            command.Parameters["@INS_" + field.Name.Replace(".", "")].Value = ConvertFieldValue(field, model) ?? DBNull.Value;
                        }
                        AnnounceCommand(command);
                        command.ExecuteNonQuery();
                    }

                    if (owned) transaction.Commit();
                }
                catch (Exception ex)
                {
                    if (owned) transaction.Rollback();
                    InitException(ex, commandText ?? "BulkInsert into " + table.Name);
                }
            });
        }

        /// <summary>TASK-1153: a chunk of a streamed bulk insert goes through this provider's native bulk path.</summary>
        protected override Task BulkInsertChunkAsync(Type type, IReadOnlyList<object> models, CancellationToken ct)
            => BulkInsertAsync(type, models, ct);

        public async Task BulkInsertAsync(Type type, IEnumerable<object> models, CancellationToken ct = default)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            var fields = table.Fields.Select(f => f.Value).Where(f => !f.IsAutoincrement).ToList();
            if (!fields.Any())
                return;

            // CR-M144: retry SQLITE_BUSY/SQLITE_LOCKED via ExecuteWithRetryAsync (cancellation still
            // propagates — OperationCanceledException is not transient). RunBulkAsync keeps that retry on
            // the own-connection path and skips it when participating in a caller's boundary.
            //
            // A bulk write must JOIN an open boundary on this database rather than open a second connection:
            // every collection-shaped repository write routes here, so this was create-many / update-many /
            // delete-many / delete-where / delete-all escaping every transaction boundary — loudly on SQLite
            // (the second connection cannot take the write lock the boundary holds) and SILENTLY on
            // PostgreSQL/MySQL (two connections are legal, so it committed and survived the owner's
            // rollback). See RunBulkAsync's remarks.
            await RunBulkAsync("BulkInsertAsync into " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqliteConnection)dbConnection;
                var transaction = (SqliteTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var columnNames = string.Join(", ", fields.Select(f => f.Name));
                    var paramNames = string.Join(", ", fields.Select(f => "@INS_" + f.Name.Replace(".", "")));
                    command.CommandText = "INSERT INTO " + TableIdentifier(table.Name)
                        + " (" + columnNames + ") VALUES (" + paramNames + ")";
                    commandText = command.CommandText;

                    foreach (var field in fields)
                    {
                        command.Parameters.AddWithValue("@INS_" + field.Name.Replace(".", ""), DBNull.Value);
                    }

                    foreach (var model in models)
                    {
                        ct.ThrowIfCancellationRequested();
                        foreach (var field in fields)
                        {
                            command.Parameters["@INS_" + field.Name.Replace(".", "")].Value = ConvertFieldValue(field, model) ?? DBNull.Value;
                        }
                        AnnounceCommand(command);
                        await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }

                    if (owned) transaction.Commit();
                }
                catch (OperationCanceledException)
                {
                    if (owned) transaction.Rollback();
                    throw;
                }
                catch (Exception ex)
                {
                    if (owned) transaction.Rollback();
                    InitException(ex, commandText ?? "BulkInsertAsync into " + table.Name);
                }
            }, ct);
        }

        /// <returns>The models whose primary key matched no row (TASK-555) — the caller reports them as not stored.
        /// Every model that does match is written.</returns>
        public IReadOnlyList<object> BulkUpdate(Type type, IEnumerable<object> models)
        {
            if (models == null || !models.Any())
                return Array.Empty<object>();

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            // TASK-555: the ONE primary-key lookup (DataBase.GetPrimaryFields falls back to Guid when no
            // [PrimaryField] is declared — the common AbstractModel case). table.GetPrimaryFields() has no fallback,
            // so for such a model these bulk paths found no key and silently updated / deleted NOTHING.
            var primaryFields = DataBase.GetPrimaryFields(type).ToList();
            if (!primaryFields.Any())
                return Array.Empty<object>();

            var allFields = table.Fields.Select(f => f.Value).ToList();
            var updateFields = allFields.Where(f => !primaryFields.Contains(f) && !f.IsAutoincrement).ToList();
            if (!updateFields.Any())
                return Array.Empty<object>();

            // CR-M144: the own-connection path keeps its ExecuteWithRetry for SQLITE_BUSY/SQLITE_LOCKED;
            // RunBulk skips the retry when participating in a caller's boundary. See BulkInsert above for
            // why a bulk write has to join an open boundary instead of opening a second connection.
            var unmatched = new List<object>();
            RunBulk("BulkUpdate " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqliteConnection)dbConnection;
                var transaction = (SqliteTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var setClauses = updateFields.Select(f => f.Name + " = @SET_" + f.Name.Replace(".", ""));
                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "UPDATE " + TableIdentifier(table.Name)
                        + " SET " + string.Join(", ", setClauses)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    foreach (var field in updateFields)
                    {
                        command.Parameters.AddWithValue("@SET_" + field.Name.Replace(".", ""), DBNull.Value);
                    }
                    foreach (var field in primaryFields)
                    {
                        command.Parameters.AddWithValue("@PK_" + field.Name.Replace(".", ""), DBNull.Value);
                    }

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter: a Guid
                    // as its string), as every other write binds them. A local copy of the Guid conversion did that here, and it is gone.
                    unmatched.Clear(); // a retried attempt starts over
                    foreach (var model in models)
                    {
                        foreach (var field in updateFields)
                        {
                            AddParameter(command, "@SET_" + field.Name.Replace(".", ""), FitStoredValue(field, field.Write(model)));   // TASK-515
                        }
                        foreach (var field in primaryFields)
                        {
                            AddParameter(command, "@PK_" + field.Name.Replace(".", ""), field.Property.GetValue(model));
                        }
                        AnnounceCommand(command);
                        if (command.ExecuteNonQuery() == 0) unmatched.Add(model);
                    }

                    if (owned) transaction.Commit();
                }
                catch (Exception ex)
                {
                    if (owned) transaction.Rollback();
                    InitException(ex, commandText ?? "BulkUpdate " + table.Name);
                }
            });
            return unmatched;
        }

        /// <returns>The models whose primary key matched no row (TASK-555) — the caller reports them as not stored.
        /// Every model that does match is written.</returns>
        public async Task<IReadOnlyList<object>> BulkUpdateAsync(Type type, IEnumerable<object> models, CancellationToken ct = default)
        {
            if (models == null || !models.Any())
                return Array.Empty<object>();

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            // TASK-555: the ONE primary-key lookup (DataBase.GetPrimaryFields falls back to Guid when no
            // [PrimaryField] is declared — the common AbstractModel case). table.GetPrimaryFields() has no fallback,
            // so for such a model these bulk paths found no key and silently updated / deleted NOTHING.
            var primaryFields = DataBase.GetPrimaryFields(type).ToList();
            if (!primaryFields.Any())
                return Array.Empty<object>();

            var allFields = table.Fields.Select(f => f.Value).ToList();
            var updateFields = allFields.Where(f => !primaryFields.Contains(f) && !f.IsAutoincrement).ToList();
            if (!updateFields.Any())
                return Array.Empty<object>();

            // CR-M144: retry SQLITE_BUSY/SQLITE_LOCKED via ExecuteWithRetryAsync — kept by RunBulkAsync on
            // the own-connection path, and skipped when participating in a caller's boundary (see its
            // remarks; a bulk write must join an open boundary rather than open a second connection).
            var unmatched = new List<object>();
            await RunBulkAsync("BulkUpdateAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqliteConnection)dbConnection;
                var transaction = (SqliteTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var setClauses = updateFields.Select(f => f.Name + " = @SET_" + f.Name.Replace(".", ""));
                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "UPDATE " + TableIdentifier(table.Name)
                        + " SET " + string.Join(", ", setClauses)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    foreach (var field in updateFields)
                    {
                        command.Parameters.AddWithValue("@SET_" + field.Name.Replace(".", ""), DBNull.Value);
                    }
                    foreach (var field in primaryFields)
                    {
                        command.Parameters.AddWithValue("@PK_" + field.Name.Replace(".", ""), DBNull.Value);
                    }

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter: a Guid
                    // as its string), as every other write binds them. A local copy of the Guid conversion did that here, and it is gone.
                    unmatched.Clear(); // a retried attempt starts over
                    foreach (var model in models)
                    {
                        ct.ThrowIfCancellationRequested();
                        foreach (var field in updateFields)
                        {
                            AddParameter(command, "@SET_" + field.Name.Replace(".", ""), FitStoredValue(field, field.Write(model)));   // TASK-515
                        }
                        foreach (var field in primaryFields)
                        {
                            AddParameter(command, "@PK_" + field.Name.Replace(".", ""), field.Property.GetValue(model));
                        }
                        AnnounceCommand(command);
                        if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 0) unmatched.Add(model);
                    }

                    if (owned) transaction.Commit();
                }
                catch (OperationCanceledException)
                {
                    if (owned) transaction.Rollback();
                    throw;
                }
                catch (Exception ex)
                {
                    if (owned) transaction.Rollback();
                    InitException(ex, commandText ?? "BulkUpdateAsync " + table.Name);
                }
            }, ct);
            return unmatched;
        }

        public void BulkDelete(Type type, IEnumerable<object> models)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            // TASK-555: the ONE primary-key lookup (DataBase.GetPrimaryFields falls back to Guid when no
            // [PrimaryField] is declared — the common AbstractModel case). table.GetPrimaryFields() has no fallback,
            // so for such a model these bulk paths found no key and silently updated / deleted NOTHING.
            var primaryFields = DataBase.GetPrimaryFields(type).ToList();
            if (!primaryFields.Any())
                return;

            // CR-M144: the own-connection path keeps its ExecuteWithRetry for SQLITE_BUSY/SQLITE_LOCKED;
            // RunBulk skips the retry when participating in a caller's boundary. See BulkInsert above for
            // why a bulk write has to join an open boundary instead of opening a second connection.
            RunBulk("BulkDelete " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqliteConnection)dbConnection;
                var transaction = (SqliteTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "DELETE FROM " + TableIdentifier(table.Name)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    foreach (var field in primaryFields)
                    {
                        command.Parameters.AddWithValue("@PK_" + field.Name.Replace(".", ""), DBNull.Value);
                    }

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter: a Guid
                    // as its string), as every other write binds them. A local copy of the Guid conversion did that here, and it is gone.
                    foreach (var model in models)
                    {
                        foreach (var field in primaryFields)
                        {
                            AddParameter(command, "@PK_" + field.Name.Replace(".", ""), field.Property.GetValue(model));
                        }
                        AnnounceCommand(command);
                        command.ExecuteNonQuery();
                    }

                    if (owned) transaction.Commit();
                }
                catch (Exception ex)
                {
                    if (owned) transaction.Rollback();
                    InitException(ex, commandText ?? "BulkDelete " + table.Name);
                }
            });
        }

        public async Task BulkDeleteAsync(Type type, IEnumerable<object> models, CancellationToken ct = default)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            // TASK-555: the ONE primary-key lookup (DataBase.GetPrimaryFields falls back to Guid when no
            // [PrimaryField] is declared — the common AbstractModel case). table.GetPrimaryFields() has no fallback,
            // so for such a model these bulk paths found no key and silently updated / deleted NOTHING.
            var primaryFields = DataBase.GetPrimaryFields(type).ToList();
            if (!primaryFields.Any())
                return;

            // CR-M144: retry SQLITE_BUSY/SQLITE_LOCKED via ExecuteWithRetryAsync — kept by RunBulkAsync on
            // the own-connection path, and skipped when participating in a caller's boundary (see its
            // remarks; a bulk write must join an open boundary rather than open a second connection).
            await RunBulkAsync("BulkDeleteAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqliteConnection)dbConnection;
                var transaction = (SqliteTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "DELETE FROM " + TableIdentifier(table.Name)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    foreach (var field in primaryFields)
                    {
                        command.Parameters.AddWithValue("@PK_" + field.Name.Replace(".", ""), DBNull.Value);
                    }

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter: a Guid
                    // as its string), as every other write binds them. A local copy of the Guid conversion did that here, and it is gone.
                    foreach (var model in models)
                    {
                        ct.ThrowIfCancellationRequested();
                        foreach (var field in primaryFields)
                        {
                            AddParameter(command, "@PK_" + field.Name.Replace(".", ""), field.Property.GetValue(model));
                        }
                        AnnounceCommand(command);
                        await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }

                    if (owned) transaction.Commit();
                }
                catch (OperationCanceledException)
                {
                    if (owned) transaction.Rollback();
                    throw;
                }
                catch (Exception ex)
                {
                    if (owned) transaction.Rollback();
                    InitException(ex, commandText ?? "BulkDeleteAsync " + table.Name);
                }
            }, ct);
        }

        #endregion
    }
}
