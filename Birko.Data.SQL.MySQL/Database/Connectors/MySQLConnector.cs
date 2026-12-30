using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Conditions;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Fields;
using Birko.Data.SQL.Stores;
using MySqlSettings = Birko.Data.SQL.MySQL.Stores.MySqlSettings;
using MySqlConnector;
using PasswordSettings = Birko.Configuration.PasswordSettings;
using RemoteSettings = Birko.Configuration.RemoteSettings;

namespace Birko.Data.SQL.Connectors
{
    /// <summary>
    /// MySQL database connector.
    /// </summary>
    public partial class MySQLConnector : AbstractAsyncConnector
    {
        private const int DefaultBulkInsertBatchSize = 1000;

        /// <summary>
        /// Initializes a new instance of the MySQLConnector class.
        /// </summary>
        /// <param name="settings">The remote settings for connection.</param>
        public MySQLConnector(RemoteSettings settings) : base(settings)
        {
        }

        /// <summary>
        /// Detects MySQL transient errors: too many connections (1040), lock wait timeout (1205),
        /// deadlock (1213), query interrupted (1317), can't-connect (2002/2003), server gone (2006),
        /// lost connection (2013).
        /// </summary>
        /// <summary>
        /// <b>False.</b> MySQL implicitly commits an open transaction before and after every DDL
        /// statement, so DDL issued on a caller's connection destroys their transaction rather than
        /// joining it.
        /// </summary>
        /// <remarks>
        /// Measured on MySQL 8.4 (TASK-243). Stores initialise lazily, so a store's <i>first</i> data
        /// access issues <c>CREATE TABLE IF NOT EXISTS</c> — and after TASK-240 that ran on the ambient
        /// boundary's connection. The boundary was therefore committed before the caller's own write even
        /// ran, and the later rollback undid nothing: three rows survived a rolled-back boundary with no
        /// error anywhere. Silent on the way in (the DDL succeeds) and silent on the way out (the rollback
        /// reports success).
        /// <para>
        /// Returning false makes <c>AbstractConnector.DoDdlCommand</c> issue schema DDL with the boundary
        /// suppressed, on a connection of its own. That is safe here for the same reason the defect exists
        /// here: MySQL permits the second connection. Measured, rather than assumed — an open transaction
        /// holding a row lock on a table does not block a concurrent
        /// <c>CREATE TABLE IF NOT EXISTS</c> on that same table (17 ms), so this is not a metadata-lock
        /// hazard. The created table is not rolled back with the caller's transaction, which is the
        /// intended outcome: schema is not part of the caller's unit of work.
        /// </para>
        /// </remarks>
        public override bool SupportsTransactionalDdl => false;

        /// <summary>
        /// TASK-833: 65535, the protocol's ceiling on a prepared statement's placeholders. The framework's filtered
        /// statements are not prepared (<c>Prepare()</c> is called only by the bulk update and delete by key, whose
        /// parameter sets are fixed), so MySqlConnector substitutes their parameters on the client and the server never
        /// counts them; the ceiling is kept so a statement that is ever prepared stays within it.
        /// </summary>
        public override int MaxCommandParameters => 65535;

        /// <summary>
        /// Column length used for an <b>indexed</b> string that declares no explicit length (TASK-248).
        /// </summary>
        /// <remarks>
        /// 255 characters. Under <c>utf8mb4</c> that is 1020 bytes, comfortably inside InnoDB's 3072-byte
        /// index-key limit even in a composite with a <c>CHAR(36)</c> Guid (1164 bytes total), and it is the
        /// conventional bound for the identifier-ish columns that actually get indexed — document numbers,
        /// codes, e-mail addresses. Raise it in a derived connector if a consumer genuinely indexes longer
        /// values, but note the index-key limit is the real ceiling, not this number.
        /// <para>
        /// Declaring <c>[MaxLengthField(n)]</c> on the property is always preferable: it is portable, it is
        /// visible at the model, and it applies on every provider rather than only here.
        /// </para>
        /// </remarks>
        protected virtual int IndexedStringColumnLength => 255;

        /// <summary>
        /// Byte width for an unlengthed <c>byte[]</c> column that an index or constraint names
        /// (TASK-266). Same number as <see cref="IndexedStringColumnLength"/>, different unit — bytes
        /// here, characters there.
        /// </summary>
        /// <remarks>
        /// MySQL's own ceiling is the 3072-byte InnoDB key (measured on 8.4.11, utf8mb4 / dynamic row
        /// format), so there is room for far more. 255 is chosen to agree with SQL Server, whose
        /// nonclustered key limit is 1700 bytes: the same model runs on both, so a width that indexes on
        /// one must index on the other.
        /// </remarks>
        protected virtual int IndexedBinaryColumnLength => 255;

        /// <inheritdoc />
        public override bool IsUniqueViolationException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is MySqlException mysqlEx)
                    return (int)mysqlEx.ErrorCode == 1062; // ER_DUP_ENTRY
            }
            return false;
        }

        /// <summary>
        /// TASK-305: 1213, deadlock (InnoDB rolls the transaction back), and 1205, lock wait timeout (the statement is
        /// rolled back, and the framework's own transaction holds only that statement). 2013, lost connection during
        /// query, and 1317, interrupted, are transient but may come after the write applied, so they are not here.
        /// </summary>
        public override bool IsNotAppliedException(Exception ex)
            => ex is MySqlException mysqlEx && (int)mysqlEx.ErrorCode is 1213 or 1205;

        public override bool IsTransientException(Exception ex)
        {
            if (base.IsTransientException(ex)) return true;
            if (ex is MySqlException mysqlEx)
            {
                switch ((int)mysqlEx.ErrorCode)
                {
                    case 1040:  // Too many connections
                    case 1205:  // Lock wait timeout exceeded
                    case 1213:  // Deadlock found
                    case 1317:  // Query execution was interrupted
                    case 2002:  // Can't connect to local MySQL server
                    case 2003:  // Can't connect to MySQL server
                    case 2006:  // MySQL server has gone away
                    case 2013:  // Lost connection during query
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// MySQL phrases a missing table as "Table 'x' doesn't exist" (error 1146). Adds that to the base
        /// SQLite match so the reader yields an empty result rather than faulting.
        /// </summary>
        /// <remarks>
        /// TASK-211 dropped the bare <c>Message.Contains("doesn't exist")</c> catch-all that sat behind the
        /// error-code test. MySQL uses that phrasing for more than a missing table — <c>1054 Unknown column</c>
        /// aside, a missing routine reads <c>FUNCTION x doesn't exist</c> — and a reader that answers "no rows"
        /// to any of them turns an error into a plausible wrong answer. <c>1146 ER_NO_SUCH_TABLE</c> is the
        /// signal; the chain is walked because the driver wraps in some paths.
        /// </remarks>
        /// <summary>
        /// TASK-293 — the table name out of <c>Table 'db.widgets' doesn't exist</c>.
        /// </summary>
        /// <remarks>
        /// Taken from between the quotes rather than after a phrase, because MySQL localises the prose in
        /// this message and never the identifier. The <c>db.</c> qualifier is stripped by
        /// <c>TrimTableName</c>, since <c>TablesCreated</c> is keyed by the bare framework table name.
        /// </remarks>
        public override string? MissingTableName(Exception ex)
        {
            var fromBase = base.MissingTableName(ex);
            if (!string.IsNullOrEmpty(fromBase)) return fromBase;
            return IsMissingTableException(ex) ? FirstQuotedToken(ex.Message) : null;
        }

        public override bool IsMissingTableException(Exception ex)
        {
            if (base.IsMissingTableException(ex)) return true;

            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is MySqlException mysqlEx) return (int)mysqlEx.ErrorCode == 1146;
            }

            // "Table 'db.widgets' doesn't exist" — the missing-TABLE wording, kept as the untyped fallback.
            // A missing routine reads "FUNCTION db.f does not exist", so requiring "table" is what separates
            // the error this may swallow from the ones it may not. (CR-L183 removed this pair from the
            // OnException handler as dead code — it was, THERE, because of `&&`/`||` precedence. Here it is
            // the whole test.)
            return ex.Message.Contains("table", StringComparison.OrdinalIgnoreCase)
                && ex.Message.Contains("doesn't exist", StringComparison.OrdinalIgnoreCase);
        }

        /// <remarks>
        /// CR-L183 removed a dead second operand here; TASK-211 replaced the remaining message substring
        /// with the typed classifier the reader uses. TASK-277 finished the job: a missing table was still
        /// answered with <c>DoInit()</c> and a <b>return</b>, so a write against a missing table reported
        /// success. The shared <c>EnsureSchemaAndReport</c> now ensures the schema and reports the failure.
        /// </remarks>
        protected override void ReportCommandException(Exception ex, string? commandText)
            => EnsureSchemaAndReport(ex, commandText);

        /// <inheritdoc />
        /// <summary>
        /// TASK-826 — a division keeps the dividend's scale plus <c>div_precision_increment</c> (4), capped at 30; a
        /// dividend with scale 26 makes the quotient keep 30 decimals.
        /// <para>TASK-888: the divisor is guarded as in a filter, so a zero fails whatever the session's <c>sql_mode</c>.</para>
        /// </summary>
        public override string ComputedDivide(string left, string right)
            => "(CAST(" + left + " AS DECIMAL(65,26)) / " + FragmentDialect.Divisor(right, typeof(decimal)) + ")";

        /// <summary>TASK-860 — an integer division is <c>DIV</c> and a <c>double</c> cast <c>DOUBLE</c> here.</summary>
        protected override Conditions.SqlValueFragmentDialect FragmentDialect
            => _mySqlFragmentDialect ??= new MySqlValueFragmentDialect(ComputedRound);

        private MySqlValueFragmentDialect? _mySqlFragmentDialect;

        /// <summary>TASK-826 — MySQL has no <c>TRUNC</c>.</summary>
        public override string ComputedTruncate(string value) => "TRUNCATE(" + value + ", 0)";

        public override string QuoteIdentifier(string identifier)
        {
            return "`" + identifier.Replace("`", "``") + "`";
        }

        /// <inheritdoc />
        /// <remarks>Backtick-quoted (TASK-262).</remarks>
        protected override char IdentifierQuoteOpen => '`';

        /// <inheritdoc />
        protected override char IdentifierQuoteClose => '`';

        /// <inheritdoc />
        public override DbConnection CreateConnection(PasswordSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(settings.Location) || string.IsNullOrEmpty(settings.Name))
            {
                throw new Exception("Invalid settings provided for MySQL connection");
            }

            if (settings is MySqlSettings mySettings)
            {
                return new MySqlConnection(mySettings.GetConnectionString());
            }

            if (settings is RemoteSettings remoteSettings)
            {
                // TASK-653: the same producer as MySqlSettings. This path interpolated the credentials raw, and it is the
                // one a host registering plain RemoteSettings runs. A SqlSettings keeps its connection timeout (TASK-164,
                // SH-M289's MySQL half).
                var sql = remoteSettings as Birko.Data.SQL.Stores.SqlSettings;
                return new MySqlConnection(Birko.Data.SQL.MySQL.Stores.MySqlSettings.ComposeConnectionString(
                    remoteSettings.Location,
                    remoteSettings.Port > 0 ? remoteSettings.Port : 3306,
                    remoteSettings.UserName,
                    remoteSettings.Password,
                    remoteSettings.Name,
                    connectionTimeout: sql?.ConnectionTimeout,
                    remoteSettings.UseSecure,
                    commandTimeout: sql?.CommandTimeout));
            }

            throw new Exception("Invalid settings provided for MySQL connection");
        }

        /// <inheritdoc />
        /// <summary>
        /// TASK-269 — MySQL's column catalogue. <c>COLUMN_TYPE</c> is used rather than
        /// <c>DATA_TYPE</c> because it carries the type <b>verbatim</b> with its parameters and its
        /// modifiers — <c>varchar(255)</c>, <c>decimal(18,2)</c>, <c>int unsigned</c>, <c>tinyint(1)</c> —
        /// which is exactly <see cref="ConvertType"/>'s vocabulary. <c>DATA_TYPE</c> gives the bare
        /// keyword and would reproduce the very defect this task exists to close: <c>decimal(18,0)</c>
        /// and <c>decimal(18,2)</c> are both just <c>decimal</c>.
        /// </summary>
        /// <remarks>
        /// Scoped to the connection's own schema via <c>DATABASE()</c>. Without it a server hosting two
        /// databases with a same-named table returns both, and the drift answer becomes whichever row
        /// arrived last. The table name is a literal here, not an identifier, so it is escaped rather
        /// than quoted (§ Conventions, TASK-253).
        /// </remarks>
        /// <summary>The reader drift uses for this provider's stored indexes (TASK-622).</summary>
        protected override Birko.Data.SQL.IndexManagement.SqlIndexManager? CreateIndexManager() => new Birko.Data.SQL.MySQL.IndexManagement.MySqlIndexManager(this);

        /// <inheritdoc />
        protected override string UnboundedLimit => "18446744073709551615";

        /// <inheritdoc />
        public override string? TableExistsSql => "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @tableName";

        protected override string? StoredColumnsSql(string tableName)
            => string.Format(
                "SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE = 'YES' AS birko_nullable, COLUMN_KEY = 'PRI' AS birko_primary FROM information_schema.COLUMNS " +
                "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{0}'",
                SqlLiteral.EscapeLiteral(PhysicalTable(tableName).Name));

        /// <summary>
        /// Identity: <c>COLUMN_TYPE</c> already matches <see cref="ConvertType"/>'s shape, and the
        /// comparison is case-insensitive.
        /// </summary>
        protected override string RenderStoredType(StoredColumn column) => column.TypeName;

        public override string ConvertType(DbType type, AbstractField field)
        {
            // TASK-1094: a [JsonField] is a JSON column; MySQL validates the text it is given (error 3140).
            if (field is JsonColumnField) return "JSON";
            switch (type)
            {
                case DbType.VarNumeric:
                case DbType.Decimal:
                    // TASK-512: a bare DECIMAL is decimal(10,0) here — 7.5 was stored as 8.
                    return BoundedDecimalType(field);
                case DbType.Double:
                    return "DOUBLE";
                case DbType.Currency:
                    return "DECIMAL(19,4)";
                case DbType.Boolean:
                    return "TINYINT(1)";
                case DbType.Time:
                    return "TIME";
                case DbType.Date:
                    return "DATE";
                case DbType.DateTime:
                case DbType.DateTime2:
                case DbType.DateTimeOffset:
                    // TASK-656: a bare DATETIME has no fractional digits, so every sub-second digit was lost (measured:
                    // ...56.1234560 read back ...56.0000000) and two writes within a second compared equal. DATETIME(6)
                    // keeps microseconds, MySQL's finest.
                    return "DATETIME(6)";
                case DbType.Int16:
                    return "SMALLINT";
                case DbType.UInt16:
                    return "SMALLINT UNSIGNED";
                case DbType.UInt32:
                    return "INT UNSIGNED";
                case DbType.Int32:
                    return "INT";
                case DbType.Int64:
                    return "BIGINT";
                case DbType.UInt64:
                    return "BIGINT UNSIGNED";
                case DbType.Single:
                    return "FLOAT";
                case DbType.SByte:
                    return "TINYINT";
                case DbType.Byte:
                    return "TINYINT UNSIGNED";
                case DbType.Object:
                case DbType.Binary:
                    // TASK-266 — MySQL cannot use a BLOB/TEXT column in a key without a key length:
                    // measured on 8.4.11, both `LONGBLOB UNIQUE` inline and CREATE INDEX over a LONGBLOB
                    // raise ERROR 1170. VARBINARY(255) is fine, and the ceiling here is the 3072-byte
                    // InnoDB key limit (VARBINARY(3072) OK, VARBINARY(3073) ERROR 1071) — wider than SQL
                    // Server's 1700, which is why the shared default is the narrower 255.
                    //
                    // Gated on `field is BinaryField` because DbType.Object shares this arm and a
                    // serialized object has no byte width to declare.
                    if (field is Fields.BinaryField binaryField)
                    {
                        if (binaryField.MaxLength != null && binaryField.MaxLength > 0)
                        {
                            return string.Format("VARBINARY({0})", binaryField.MaxLength);
                        }
                        if (binaryField.IsInIndexKey)
                        {
                            return string.Format("VARBINARY({0})", IndexedBinaryColumnLength);
                        }
                    }
                    return "LONGBLOB";
                case DbType.Guid:
                    return "CHAR(36)";
                case DbType.String:
                case DbType.StringFixedLength:
                case DbType.AnsiString:
                case DbType.AnsiStringFixedLength:
                default:
                    if (field is { TextLength: int textLength }) // TASK-268: a CharField's length, a TimeOnly's 8
                    {
                        return string.Format("VARCHAR({0})", textLength);
                    }
                    // TASK-248: an INDEXED unbounded string must be bounded on MySQL, because MySQL cannot
                    // index a BLOB/TEXT column without a key length -- measured on 8.4 as
                    // "ERROR 1170: BLOB/TEXT column 'x' used in key specification without a key length",
                    // for UNIQUE and plain indexes alike. So after TASK-245 fixed the statement syntax, an
                    // index over a plain `string` still could not be built here; it merely failed with 1170
                    // instead of 1064, recorded and invisible.
                    //
                    // Scoped to MySQL on purpose -- but note the reason narrowed in TASK-257. SQLite (type
                    // affinity) and PostgreSQL (btree over TEXT) index an unbounded string happily and
                    // genuinely ignore this flag. **MSSql does not**, and the comment that once stood here
                    // said it did: it emitted TEXT, which SQL Server refuses as an index key (Msg 1919), so
                    // no declared index over an unlengthed string had ever been built there either. MSSql now
                    // bounds such a column too, reading the wider AbstractField.IsInIndexKey.
                    //
                    // TASK-265 closed that gap here too, and only after the live measurement TASK-257
                    // insisted on. Measured on 8.4.11: `LONGTEXT UNIQUE` and `LONGTEXT PRIMARY KEY` are both
                    // ERROR 1170 at CREATE TABLE, while VARCHAR(255) accepts both; a 300-character write into
                    // the bounded column is ERROR 1406 with 0 rows stored, so the constraint is not quietly
                    // weakened (sql_mode carries STRICT_TRANS_TABLES, the 8.x default -- without it MySQL
                    // truncates with a warning instead, which WOULD weaken it).
                    //
                    // So this now reads the wider IsInIndexKey, matching MSSql. The scope that remained when
                    // it was made is worth recording: TASK-275 had already moved every NULLABLE [UniqueField]
                    // column onto a synthesised index, which set IsIndexed and bounded it through the branch
                    // below. What was still broken here was the shapes that keep an inline constraint -- a
                    // [RequiredField] unique column and a [PrimaryField] one.
                    //
                    // 7 live consumer entities (Symbio's docnumber/email UNIQUE composites) declare exactly
                    // this shape and work correctly on PostgreSQL today -- so refusing the declaration
                    // framework-wide, or bounding the column on every provider, would break working
                    // deployments to fix one provider. MySQL's own 3072-byte index-key limit means SOME bound
                    // is unavoidable here regardless: the divergence is the provider's, not the framework's.
                    //
                    // A prefix index (`ux(Col(64))`) was rejected: every real case is UNIQUE, and a prefix
                    // makes the constraint WEAKER than declared -- it rejects two genuinely different values
                    // whose first n characters match. A bounded column refuses the over-long write instead,
                    // which is a loud, correct failure rather than a quiet, wrong constraint.
                    else if (field.IsInIndexKey)
                    {
                        return string.Format("VARCHAR({0})", IndexedStringColumnLength);
                    }
                    else
                    {
                        return "LONGTEXT";
                    }
            }
        }

        /// <summary>
        /// The expression form, <c>DEFAULT (literal)</c>. A plain literal default on <c>LONGTEXT</c> — every
        /// unbounded string, and <c>TimeOnly</c> — is ERROR 1101; the parenthesised form is accepted on every
        /// column type the framework emits (TASK-510, measured on 8.4 under strict mode).
        /// </summary>
        protected override string DefaultClause(string literal) => " DEFAULT (" + literal + ")";

        /// <summary>
        /// A <c>[UtcField]</c> column is <c>DATETIME</c> here, which has no offset, so the default is the UTC
        /// wall clock — what the driver itself stores for a bound <see cref="DateTimeOffset"/>.
        /// </summary>
        public override string DefaultValueLiteral(object value)
            => value is DateTimeOffset dto ? base.DefaultValueLiteral(dto.UtcDateTime) : base.DefaultValueLiteral(value);

        /// <inheritdoc />
        public override string FieldDefinition(AbstractField field)
        {
            var result = new StringBuilder();
            if (field != null)
            {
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
                // TASK-275 — see AbstractField.UsesInlineUniqueConstraint. Behaviour-preserving here
                // (MySQL treats NULLs as distinct either way); the shape changes so all four providers
                // express a nullable unique column the same way.
                if (field.UsesInlineUniqueConstraint && !field.IsPrimary)
                {
                    result.AppendFormat(" UNIQUE");
                }
                if (field.IsNotNull)
                {
                    result.AppendFormat(" NOT NULL");
                }
                if (field.IsAutoincrement)
                {
                    result.AppendFormat(" AUTO_INCREMENT");
                }
            }
            return result.ToString();
        }

        /// <inheritdoc />
        /// <remarks>TASK-656: date-time columns are <c>DATETIME(6)</c>, and MySQL requires the default's precision to match.</remarks>
        public override string CurrentTimestampDefault => "CURRENT_TIMESTAMP(6)";

        /// <inheritdoc />
        // TASK-295 — CreateTableCore, not CreateTable: the public wrapper on AbstractConnector owns
        // RecordTableCreated, and while this was an override of the public method that bookkeeping was
        // skipped entirely on this provider. TablesCreated was permanently empty here, so TASK-286's
        // annotation, TASK-287's escape channel and TASK-288's healing were all inert.
        protected override void CreateTableCore(string name, IEnumerable<string> fields)
        {
            // DoDdlCommand, not DoCommand: on a provider whose DDL is not transactional this must not run
            // on an ambient boundary's connection, because the statement would implicitly commit it
            // (TASK-243). inOwnTransaction: false keeps this emitter autocommitted exactly as it was.
            DoDdlCommand((command) =>
            {
                command.CommandText =
                    "CREATE TABLE IF NOT EXISTS "
                    + TableIdentifier(name)
                    + " ("
                    + string.Join(", ", fields.Where(x => !string.IsNullOrEmpty(x)))
                    + ")";
            }, (command) =>
            {
                command.ExecuteNonQuery();
            }, true, inOwnTransaction: false);
        }

        #region Index DDL — MySQL has no conditional form (TASK-245)

        /// <summary>
        /// MySQL rejects <c>IF NOT EXISTS</c> on <c>CREATE INDEX</c>, so this never emits it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-245. Measured on MySQL 8.4: <c>CREATE INDEX IF NOT EXISTS ix ON T (v)</c> is
        /// <c>ERROR 1064</c>, a syntax error — so the base statement never ran and <b>every</b> declared
        /// index on a MySQL entity was absent, silently, since TASK-204 made schema-ensure record rather
        /// than throw. MSSql overrides the emitter with a <c>sys.indexes</c> guard and PostgreSQL/SQLite
        /// support the clause natively, which left MySQL as the one provider that neither overrode nor
        /// supported it.
        /// </para>
        /// <para>
        /// The <c>conditional</c> parameter is therefore accepted and <b>ignored for the statement</b>:
        /// MySQL has no conditional spelling either way. What it controls is whether
        /// <c>CreateIndexes</c> tolerates the resulting error — see
        /// <see cref="IsIndexAlreadyExistsException"/>. Columns are emitted bare and the table quoted,
        /// inherited from the base rather than re-decided here (§ Conventions).
        /// </para>
        /// </remarks>
        public override string CreateIndexSql(string tableName, Tables.IndexDefinition index, bool conditional = true)
        {
            var columns = string.Join(", ", index.Columns.Select(c =>
                c.ColumnName + (c.IsDescending ? " DESC" : "")));

            var unique = index.Unique ? "UNIQUE " : "";
            // TASK-273 — IndexPredicateClause drops a term only where dropping it preserves the meaning
            // (a non-unique index, or an IS NOT NULL term over one of the index's own key columns) and
            // THROWS otherwise, because the unfiltered index would then be STRICTER than declared.
            // CreateIndexes refuses those cases before reaching this emitter, via the same
            // CanDropIndexPredicate producer; the call is kept so a direct caller cannot get a quietly
            // different statement.
            return $"CREATE {unique}INDEX {QuoteIdentifier(index.Name)} ON {TableIdentifier(tableName)} ({columns})"
                 + IndexPredicateClause(index);
        }

        /// <summary>
        /// MySQL supports no partial/filtered index — <c>CREATE INDEX … WHERE …</c> is <c>ERROR 1064</c>,
        /// measured on 8.4.11. It is the only provider of the four that answers false here (TASK-273).
        /// </summary>
        /// <remarks>
        /// MySQL 8.0.13+ <i>can</i> emulate the filtered unique index with a functional key part —
        /// <c>UNIQUE (TenantGuid, (CASE WHEN DeletedAt IS NULL THEN Number END))</c>, measured enforcing
        /// exactly the right rule on 8.4.11. That is deliberately not done: it is a statement shape nothing
        /// else in this framework emits, the index stops serving plain <c>Number = 'A'</c> lookups, it matches
        /// PostgreSQL/SQLite NULL semantics but not MSSql's when a key column is NULL, and
        /// <c>DropIndexSql</c> / <c>ListIndexesSql</c> would then meet an expression column. Recorded in
        /// TASK-273 § Out of scope with the measurement, so this is a decision rather than a gap.
        /// </remarks>
        public override bool SupportsPartialIndexes => false;

        /// <summary>
        /// MySQL's <c>DROP INDEX</c> takes no <c>IF EXISTS</c> and <b>requires</b> <c>ON &lt;table&gt;</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-245 — the base emitted <c>DROP INDEX IF EXISTS `name`</c>, which is wrong twice over on
        /// MySQL: measured <c>ERROR 1064</c> for the <c>IF EXISTS</c>, and the mandatory <c>ON</c> clause
        /// missing entirely. So no declared index could be dropped here either.
        /// </para>
        /// <para>
        /// <b>Dropping an absent index therefore throws</b> (<c>ERROR 1091</c>), where the base's
        /// <c>IF EXISTS</c> tolerated it. That is deliberate and provider-local: a <c>DropIndexes</c> caller
        /// named a specific index, and the migrations <c>SqlSchemaBuilder.DropIndex</c> step should fail
        /// loudly rather than silently skip. It is <b>not</b> paired with an "already gone" tolerance,
        /// because unlike <c>CREATE</c> there is no conditional form being emulated here.
        /// </para>
        /// </remarks>
        public override string DropIndexSql(string tableName, Tables.IndexDefinition index)
        {
            return $"DROP INDEX {QuoteIdentifier(index.Name)} ON {TableIdentifier(tableName)}";
        }

        /// <summary>
        /// MySQL error <b>1061</b> — <c>Duplicate key name</c> — is "the index you asked for is already
        /// there", which is what the other three providers report as success.
        /// </summary>
        /// <remarks>
        /// <para>
        /// TASK-245. Matched on the error <b>code</b>, never the message, and the <c>InnerException</c> chain
        /// is walked because <c>AbstractConnector.InitException</c> re-throws every command failure as
        /// <c>new Exception(commandText, ex)</c> — the same reason
        /// <see cref="IsMissingTableException"/> walks it.
        /// </para>
        /// <para>
        /// <b>1061 only.</b> 1062 (<c>Duplicate entry</c>) is a UNIQUE index over data that already violates
        /// it — genuinely unbuildable, and it must keep reaching the recorder so TASK-204 holds; 1170
        /// (<c>BLOB/TEXT column used in key specification without a key length</c>) is an unbounded string
        /// column, also unbuildable. Widening this predicate to any <c>MySqlException</c> would swallow both.
        /// </para>
        /// <para>
        /// Note 1061 also fires for a same-name index over <i>different</i> columns, so such an index is
        /// silently accepted. That is faithful rather than a hole: measured on PostgreSQL 16,
        /// <c>CREATE INDEX IF NOT EXISTS</c> likewise reports <i>"relation already exists, skipping"</i> and
        /// keeps the old definition, and MSSql's guard compares the name alone.
        /// </para>
        /// </remarks>
        public override bool IsIndexAlreadyExistsException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is MySqlException mysqlEx)
                {
                    return (int)mysqlEx.ErrorCode == 1061;  // ER_DUP_KEYNAME
                }
            }
            return false;
        }

        /// <summary>
        /// MySQL error <b>1091</b> — <c>Can't DROP '...'; check that column/key exists</c> — is "the index you
        /// asked to drop is already gone", which every other provider reports as success because its
        /// <c>DROP INDEX</c> carries <c>IF EXISTS</c> and MySQL's cannot.
        /// </summary>
        /// <remarks>
        /// TASK-249, and it is consumed only by <c>SqlIndexManager.DropAsync</c> — not by the connector's
        /// <c>DropIndexes</c>, which must keep failing loudly for a caller that named a specific index.
        /// Matched on the code, chain-walked, for the same reasons as the 1061 twin above.
        /// </remarks>
        public override bool IsIndexMissingException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is MySqlException mysqlEx)
                {
                    return (int)mysqlEx.ErrorCode == 1091;  // ER_CANT_DROP_FIELD_OR_KEY
                }
            }
            return false;
        }

        #endregion

        #region Native Bulk Operations

        // NOTE (CR-L185): if a bulk operation fails because the table does not yet exist, the transaction
        // is rolled back and InitException -> ReportCommandException creates the table (DoInit) but does
        // NOT re-run the bulk command, so the bulk payload is silently dropped (no exception, no retry).
        // This is the inherited framework auto-init behavior shared by the other SQL dialects — the
        // single-row CRUD path tolerates it, the bulk path does not. Callers must ensure the schema exists
        // (InitAsync / a prior single-row write / CreateTable) before the first bulk operation.

        public void BulkInsert(Type type, IEnumerable<object> models)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            var fields = table.Fields.Select(f => f.Value).Where(f => !f.IsAutoincrement).ToList();
            if (!fields.Any())
                return;

            var fieldCount = fields.Count;
            var batchSize = _settings is MySqlSettings mySettings ? mySettings.BulkInsertBatchSize : DefaultBulkInsertBatchSize;
            var maxBatchSize = Math.Min(batchSize, 65535 / fieldCount);
            if (maxBatchSize < 1)
                maxBatchSize = 1;

            var columnNames = string.Join(", ", fields.Select(f => QuoteIdentifier(f.Name)));
            var modelList = models as IList<object> ?? models.ToList();

            // A bulk write must JOIN an open boundary on this database rather than open a second connection.
            // On MySQL two connections are perfectly legal, so before this the statements committed on their
            // own transaction and SURVIVED the owner's rollback with no error anywhere — the quiet half of
            // the defect, and the one most likely to be in production. retryWhenOwned: false keeps the
            // own-connection path exactly as it shipped; it never retried and this fix is not the place to
            // start (see AbstractConnector.RunBulk).
            RunBulk("BulkInsert into " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (MySqlConnection)dbConnection;
                var transaction = (MySqlTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    for (var batchStart = 0; batchStart < modelList.Count; batchStart += maxBatchSize)
                    {
                        var batchEnd = Math.Min(batchStart + maxBatchSize, modelList.Count);
                        var batchCount = batchEnd - batchStart;

                        using var command = connection.CreateCommand();
                        command.Transaction = transaction;

                        var sb = new StringBuilder();
                        sb.Append("INSERT INTO ");
                        sb.Append(TableIdentifier(table.Name));
                        sb.Append(" (");
                        sb.Append(columnNames);
                        sb.Append(") VALUES ");

                        for (var rowIdx = 0; rowIdx < batchCount; rowIdx++)
                        {
                            if (rowIdx > 0)
                                sb.Append(", ");

                            sb.Append('(');
                            for (var fieldIdx = 0; fieldIdx < fieldCount; fieldIdx++)
                            {
                                if (fieldIdx > 0)
                                    sb.Append(", ");

                                var paramName = "@P" + rowIdx + "_" + fieldIdx;
                                sb.Append(paramName);

                                var model = modelList[batchStart + rowIdx];
                                command.Parameters.Add(new MySqlParameter(paramName, JsonText.Unwrap(fields[fieldIdx].Write(model)) ?? DBNull.Value));
                            }
                            sb.Append(')');
                        }

                        command.CommandText = sb.ToString();
                        commandText = command.CommandText;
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
            }, retryWhenOwned: false);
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

            var fieldCount = fields.Count;
            var batchSize = _settings is MySqlSettings mySettings ? mySettings.BulkInsertBatchSize : DefaultBulkInsertBatchSize;
            var maxBatchSize = Math.Min(batchSize, 65535 / fieldCount);
            if (maxBatchSize < 1)
                maxBatchSize = 1;

            var columnNames = string.Join(", ", fields.Select(f => QuoteIdentifier(f.Name)));
            var modelList = models as IList<object> ?? models.ToList();

            // Joins an open boundary instead of opening a second connection — see BulkInsert above.
            await RunBulkAsync("BulkInsertAsync into " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (MySqlConnection)dbConnection;
                var transaction = (MySqlTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    for (var batchStart = 0; batchStart < modelList.Count; batchStart += maxBatchSize)
                    {
                        ct.ThrowIfCancellationRequested();

                        var batchEnd = Math.Min(batchStart + maxBatchSize, modelList.Count);
                        var batchCount = batchEnd - batchStart;

                        using var command = connection.CreateCommand();
                        command.Transaction = transaction;

                        var sb = new StringBuilder();
                        sb.Append("INSERT INTO ");
                        sb.Append(TableIdentifier(table.Name));
                        sb.Append(" (");
                        sb.Append(columnNames);
                        sb.Append(") VALUES ");

                        for (var rowIdx = 0; rowIdx < batchCount; rowIdx++)
                        {
                            if (rowIdx > 0)
                                sb.Append(", ");

                            sb.Append('(');
                            for (var fieldIdx = 0; fieldIdx < fieldCount; fieldIdx++)
                            {
                                if (fieldIdx > 0)
                                    sb.Append(", ");

                                var paramName = "@P" + rowIdx + "_" + fieldIdx;
                                sb.Append(paramName);

                                var model = modelList[batchStart + rowIdx];
                                command.Parameters.Add(new MySqlParameter(paramName, JsonText.Unwrap(fields[fieldIdx].Write(model)) ?? DBNull.Value));
                            }
                            sb.Append(')');
                        }

                        command.CommandText = sb.ToString();
                        commandText = command.CommandText;
                        AnnounceCommand(command);
                        await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }

                    if (owned) await transaction.CommitAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (owned) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
                catch (Exception ex)
                {
                    if (owned) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    InitException(ex, commandText ?? "BulkInsertAsync into " + table.Name);
                }
            }, ct, retryWhenOwned: false);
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

            // Joins an open boundary instead of opening a second connection — see BulkInsert above.
            var unmatched = new List<object>();
            RunBulk("BulkUpdate " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (MySqlConnection)dbConnection;
                var transaction = (MySqlTransaction)dbTransaction;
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
                        command.Parameters.Add(new MySqlParameter("@SET_" + field.Name.Replace(".", ""), DBNull.Value));
                    }
                    foreach (var field in primaryFields)
                    {
                        command.Parameters.Add(new MySqlParameter("@PK_" + field.Name.Replace(".", ""), DBNull.Value));
                    }
                    command.Prepare();
                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter), as
                    // every other write binds them; assigning .Value to a placeholder skipped the conversion (see BulkDelete).

                    unmatched.Clear(); // a retried attempt starts over
                    foreach (var model in models)
                    {
                        foreach (var field in updateFields)
                        {
                            AddParameter(command, "@SET_" + field.Name.Replace(".", ""), field.Write(model));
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
            }, retryWhenOwned: false);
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

            // Joins an open boundary instead of opening a second connection — see BulkInsert above.
            var unmatched = new List<object>();
            await RunBulkAsync("BulkUpdateAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (MySqlConnection)dbConnection;
                var transaction = (MySqlTransaction)dbTransaction;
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
                        command.Parameters.Add(new MySqlParameter("@SET_" + field.Name.Replace(".", ""), DBNull.Value));
                    }
                    foreach (var field in primaryFields)
                    {
                        command.Parameters.Add(new MySqlParameter("@PK_" + field.Name.Replace(".", ""), DBNull.Value));
                    }
                    await command.PrepareAsync(ct).ConfigureAwait(false);
                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter), as
                    // every other write binds them; assigning .Value to a placeholder skipped the conversion (see BulkDelete).

                    unmatched.Clear(); // a retried attempt starts over
                    foreach (var model in models)
                    {
                        ct.ThrowIfCancellationRequested();
                        foreach (var field in updateFields)
                        {
                            AddParameter(command, "@SET_" + field.Name.Replace(".", ""), field.Write(model));
                        }
                        foreach (var field in primaryFields)
                        {
                            AddParameter(command, "@PK_" + field.Name.Replace(".", ""), field.Property.GetValue(model));
                        }
                        AnnounceCommand(command);
                        if (await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false) == 0) unmatched.Add(model);
                    }

                    if (owned) await transaction.CommitAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (owned) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
                catch (Exception ex)
                {
                    if (owned) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    InitException(ex, commandText ?? "BulkUpdateAsync " + table.Name);
                }
            }, ct, retryWhenOwned: false);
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

            // Joins an open boundary instead of opening a second connection — see BulkInsert above.
            RunBulk("BulkDelete " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (MySqlConnection)dbConnection;
                var transaction = (MySqlTransaction)dbTransaction;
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
                        command.Parameters.Add(new MySqlParameter("@PK_" + field.Name.Replace(".", ""), DBNull.Value));
                    }
                    command.Prepare();
                    // TASK-1007 (rule 28): each row's values are bound through AddParameter, which replaces the placeholder at its position
                    // with a parameter from ConvertParameterValue + CreateParameter, as every other write binds it. Assigning .Value to the
                    // placeholder skipped that: an enum key reached Npgsql unconverted and the delete threw (measured), as SQL Server's did
                    // before TASK-854.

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
            }, retryWhenOwned: false);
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

            // Joins an open boundary instead of opening a second connection — see BulkInsert above.
            await RunBulkAsync("BulkDeleteAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (MySqlConnection)dbConnection;
                var transaction = (MySqlTransaction)dbTransaction;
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
                        command.Parameters.Add(new MySqlParameter("@PK_" + field.Name.Replace(".", ""), DBNull.Value));
                    }
                    await command.PrepareAsync(ct).ConfigureAwait(false);
                    // TASK-1007 (rule 28): each row's values are bound through AddParameter, which replaces the placeholder at its position
                    // with a parameter from ConvertParameterValue + CreateParameter, as every other write binds it. Assigning .Value to the
                    // placeholder skipped that: an enum key reached Npgsql unconverted and the delete threw (measured), as SQL Server's did
                    // before TASK-854.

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

                    if (owned) await transaction.CommitAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (owned) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
                catch (Exception ex)
                {
                    if (owned) await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                    InitException(ex, commandText ?? "BulkDeleteAsync " + table.Name);
                }
            }, ct, retryWhenOwned: false);
        }

        #endregion
    }
}
