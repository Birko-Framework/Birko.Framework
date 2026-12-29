using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Conditions;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Fields;
using Birko.Data.SQL.Stores;
using MSSqlSettings = Birko.Data.SQL.MSSql.Stores.MSSqlSettings;
using PasswordSettings = Birko.Configuration.PasswordSettings;
using RemoteSettings = Birko.Configuration.RemoteSettings;

namespace Birko.Data.SQL.Connectors
{
    public partial class MSSqlConnector : AbstractAsyncConnector
    {
        public MSSqlConnector(Birko.Configuration.RemoteSettings settings) : base(settings)
        {
        }

        /// <remarks>
        /// TASK-277. Two things were wrong here and both are now handled by the shared
        /// <c>AbstractConnector.EnsureSchemaAndReport</c>. It answered a missing table with <c>DoInit()</c>
        /// and a <b>return</b>, so a write against a missing table reported success and lost the row. And it
        /// classified by raw message substring — <c>"Invalid object name"</c>, case-sensitively — which is
        /// the very shape TASK-211 removed from the PostgreSQL and MySQL handlers and never got to here;
        /// <see cref="IsMissingTableException"/> already tests SQL Server error <b>208</b> as well as that
        /// wording, so routing through it is both narrower and case-correct.
        /// </remarks>
        protected override void ReportCommandException(Exception ex, string? commandText)
            => EnsureSchemaAndReport(ex, commandText);


        /// <summary>
        /// Detects SQL Server transient errors: deadlocks (1205), timeouts (-2),
        /// transport-level errors (20), login failures (64), resource busy (49920), etc.
        /// </summary>
        /// <inheritdoc />
        public override bool IsUniqueViolationException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is SqlException sqlEx)
                {
                    foreach (SqlError error in sqlEx.Errors)
                        if (error.Number == 2601 || error.Number == 2627) return true; // unique index / constraint
                    return false;
                }
            }
            return false;
        }

        /// <summary>
        /// TASK-305: 1205, deadlock victim. SQL Server has rolled the victim's transaction back ("Rerun the transaction"),
        /// so it applied nothing. A timeout (-2) or a dropped connection is transient but may come after the write
        /// applied, so it is not here; nor are the Azure service errors, which do not say what ran.
        /// </summary>
        public override bool IsNotAppliedException(Exception ex)
        {
            if (ex is SqlException sqlEx)
            {
                foreach (SqlError error in sqlEx.Errors)
                    if (error.Number == 1205) return true;
            }
            return false;
        }

        public override bool IsTransientException(Exception ex)
        {
            if (base.IsTransientException(ex)) return true;
            if (ex is SqlException sqlEx)
            {
                foreach (SqlError error in sqlEx.Errors)
                {
                    switch (error.Number)
                    {
                        case -2:     // Timeout
                        case 20:     // Transport-level error
                        case 64:     // Connection was established but login failed
                        case 233:    // Connection closed by server
                        case 1205:   // Deadlock victim
                        case 10053:  // Transport-level error (network)
                        case 10054:  // Connection reset by peer
                        case 10060:  // Network timeout
                        case 40143:  // Connection could not be initialized
                        case 40197:  // Service error processing request
                        case 40501:  // Service busy
                        case 40613:  // Database unavailable
                        case 49918:  // Not enough resources
                        case 49919:  // Cannot process request (too many operations)
                        case 49920:  // Cannot process request (too many operations)
                            return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// SQL Server phrases a missing table as "Invalid object name 'x'" (error 208). Adds that to the
        /// base SQLite match so the reader yields an empty result rather than faulting.
        /// </summary>
        /// <summary>
        /// TASK-293 — the object name out of <c>Invalid object name 'dbo.Widgets'.</c>
        /// </summary>
        /// <remarks>
        /// Taken from between the quotes, and the schema qualifier is stripped by <c>TrimTableName</c>
        /// because <c>TablesCreated</c> is keyed by the bare framework table name. SQL Server does not
        /// expose the object name as a structured field on <c>SqlError</c>, so the message is the only
        /// source; error 208 is what says the message has this shape.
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
            if (ex is SqlException sqlEx)
            {
                foreach (SqlError error in sqlEx.Errors)
                {
                    if (error.Number == 208) return true;
                }
            }
            return ex.Message.Contains("Invalid object name", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// TASK-826 — SQL Server sizes a decimal quotient from both operands' types and, past 38 digits, cuts its scale to
        /// as few as six. These casts keep 12 decimals for a dividend of up to 18 integer digits and a divisor of up to
        /// 8 decimals.
        /// </summary>
        public override string ComputedDivide(string left, string right)
            => "(CAST(" + left + " AS DECIMAL(38,20)) / CAST(" + right + " AS DECIMAL(28,8)))";

        /// <summary>
        /// TASK-826 — the half-to-even test multiplies the value by a power of ten; on a 38-digit value SQL Server would
        /// cut the product's scale (rounding it, which can fake a midpoint), so the value is first narrowed to 32 digits.
        /// </summary>
        public override string ComputedRound(string value, int digits, MidpointRounding mode)
            => base.ComputedRound("CAST(" + value + " AS DECIMAL(32,12))", digits, mode);

        /// <summary>TASK-869 — the portable fragment with this rounding, and an exact ordinal string comparison.</summary>
        protected override Conditions.SqlValueFragmentDialect FragmentDialect
            => _msSqlFragmentDialect ??= new MSSqlValueFragmentDialect(ComputedRound);

        private MSSqlValueFragmentDialect? _msSqlFragmentDialect;

        /// <summary>TASK-826 — SQL Server has no <c>TRUNC</c>; <c>ROUND(v, 0, 1)</c> truncates.</summary>
        public override string ComputedTruncate(string value) => "ROUND(" + value + ", 0, 1)";

        public override string QuoteIdentifier(string identifier)
        {
            return "[" + identifier.Replace("]", "]]") + "]";
        }

        /// <inheritdoc />
        /// <remarks>Bracket-quoted, so the delimiters differ from each other (TASK-262).</remarks>
        protected override char IdentifierQuoteOpen => '[';

        /// <inheritdoc />
        protected override char IdentifierQuoteClose => ']';

        public override DbConnection CreateConnection(PasswordSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(settings.Location) || string.IsNullOrEmpty(settings.Name))
            {
                throw new Exception("No path provided");
            }

            if (settings is MSSqlSettings msSettings)
            {
                return new SqlConnection(msSettings.GetConnectionString());
            }

            if (settings is RemoteSettings remotesettings)
            {
                // CR-M136: build the connection string through MSSqlSettings.GetConnectionString()
                // rather than a divergent inline string. The previous inline form hard-coded
                // MultipleActiveResultSets=False and omitted TrustServerCertificate / Connection Timeout,
                // so behaviour silently differed from the typed MSSqlSettings path. Deriving an
                // MSSqlSettings from the RemoteSettings values yields one consistent builder.
                var derived = new MSSqlSettings(
                    remotesettings.Location!,
                    remotesettings.Name!,
                    remotesettings.UserName,
                    remotesettings.Password,
                    remotesettings.Port,
                    remotesettings.UseSecure);
                // SH-M289 (TASK-164): a SqlSettings carries timeouts the derived instance would re-default.
                if (remotesettings is Birko.Data.SQL.Stores.SqlSettings sqlSettings)
                {
                    derived.ConnectionTimeout = sqlSettings.ConnectionTimeout;
                    derived.CommandTimeout = sqlSettings.CommandTimeout;
                }
                return new SqlConnection(derived.GetConnectionString());
            }

            throw new Exception("No path provided");
        }

        /// <summary>
        /// Column length used for a string that declares no explicit length but sits in an <b>index key</b>
        /// (TASK-257).
        /// </summary>
        /// <remarks>
        /// 255 characters = 510 bytes under NVARCHAR. That fits SQL Server's index-key limits (1700 bytes
        /// nonclustered, 900 clustered) for a single-column key and for a composite of up to <b>three</b> such
        /// columns (1530 bytes) — measured on 2022.
        /// <para>
        /// <b>It does NOT cap the per-index total, and four of them overflow.</b> A <c>[CompositeIndex]</c> over
        /// four unlengthed strings is 4 × 510 = 2040 bytes: SQL Server <i>creates</i> that index (with warning
        /// 1708) and then fails the <b>INSERT</b> with Msg 1946, <i>"The index entry of length 2040 bytes …
        /// exceeds the maximum length of 1700 bytes"</i> — measured. So a wide composite trades this task's
        /// loud DDL failure for a deferred, data-dependent write failure. Nothing here prevents that; declare
        /// <c>[MaxLengthField(n)]</c> on the participating columns when a composite has four or more string
        /// members. Recorded rather than fixed because capping a per-index budget is a different design
        /// question from typing a column, and it needs its own task.
        /// </para>
        /// <para>
        /// The number matches <c>MySQLConnector.IndexedStringColumnLength</c> on purpose: a value that indexes
        /// on one server must index on the other, because the same model runs on both. Per-provider headroom
        /// would buy nothing real — the columns that actually get indexed are document numbers, codes and
        /// e-mail addresses — and would cost a divergence someone later has to explain.
        /// </para>
        /// <para>
        /// <b>Raising it in a derived connector is not a one-line escape hatch.</b> <c>MSSqlStore&lt;T&gt;</c> /
        /// <c>AsyncMSSqlStore&lt;T&gt;</c> bind <c>MSSqlConnector</c> as their concrete type argument and
        /// <c>DataBase.GetConnector&lt;DB&gt;</c> instantiates exactly that type, so a subclass overriding this
        /// property never reaches DDL through any shipped store — a consumer must also declare its own store
        /// bound to the derived connector. Stated because a guard whose opt-out does not actually open is a
        /// wall wearing a door's label (§ SH-H037).
        /// </para>
        /// <para>
        /// Declaring <c>[MaxLengthField(n)]</c> on the property is preferable and needs none of that: it is
        /// visible at the model and honoured on MSSql, MySQL and PostgreSQL. It is <i>not</i> honoured on
        /// SQLite, which returns <c>TEXT</c> for every string and never reads the declared length — harmless
        /// there, since type affinity indexes it anyway, but "portable to every provider" would overstate it.
        /// </para>
        /// </remarks>
        protected virtual int IndexedStringColumnLength => 255;

        /// <summary>
        /// Byte width for an unlengthed <c>byte[]</c> column that an index or constraint names
        /// (TASK-266). Matches <see cref="IndexedStringColumnLength"/>'s number on purpose, though the
        /// unit differs — bytes here, characters there.
        /// </summary>
        /// <remarks>
        /// The real ceiling is SQL Server's 1700-byte nonclustered index key, not 255: measured on
        /// 16.0.4265.3, <c>VARBINARY(901) UNIQUE</c> is accepted. 255 is chosen to agree with MySQL, whose
        /// own limit is 3072 bytes — the same model runs on both servers, so a width that indexes on one
        /// must index on the other. Override to widen; a test covers the override, because "the real
        /// ceiling is the key limit, not this number" is otherwise a comment nothing enforces.
        /// </remarks>
        protected virtual int IndexedBinaryColumnLength => 255;

        /// <summary>
        /// TASK-269 — SQL Server's column catalogue.
        /// </summary>
        /// <remarks>
        /// <c>sys.columns</c> rather than <c>information_schema.COLUMNS</c>: the latter reports
        /// <c>character_maximum_length</c> as <c>-1</c> for MAX but silently omits columns of types it
        /// cannot describe, while <c>sys.columns</c> is the server's own definitive list.
        /// <c>OBJECT_ID</c> resolves the name in the current schema, so the literal is escaped
        /// (§ Conventions, TASK-253) rather than quoted as an identifier.
        /// </remarks>
        /// <summary>
        /// Literals compare under the current database's default collation, which is also the one column references
        /// resolve under, so <c>'a' = 'A'</c> answers whether <c>SupplierVatin</c> reaches <c>suppliervatin</c> (TASK-611).
        /// </summary>
        protected override string? IdentifierCaseSensitivitySql => "SELECT CASE WHEN N'a' = N'A' THEN 0 ELSE 1 END";

        /// <summary>The reader drift uses for this provider's stored indexes (TASK-622).</summary>
        protected override Birko.Data.SQL.IndexManagement.SqlIndexManager? CreateIndexManager() => new Birko.Data.SQL.MSSql.IndexManagement.MSSqlIndexManager(this);

        /// <inheritdoc />
        // TASK-272: OBJECT_ID over the rendered relation (TableExistsArgument): the declared schema, else the default one.
        public override string? TableExistsSql => "SELECT CASE WHEN OBJECT_ID(@tableName, N'U') IS NULL THEN 0 ELSE 1 END";

        /// <inheritdoc />
        public override object TableExistsArgument(string table) => TableIdentifier(table);

        protected override string? StoredColumnsSql(string tableName)
            => string.Format(
                "SELECT c.name, t.name, c.max_length, c.precision, c.scale, c.is_nullable AS birko_nullable, " +
                "CASE WHEN EXISTS (SELECT 1 FROM sys.index_columns ic JOIN sys.indexes ix ON ix.object_id = ic.object_id " +
                "AND ix.index_id = ic.index_id WHERE ix.is_primary_key = 1 AND ic.object_id = c.object_id " +
                "AND ic.column_id = c.column_id) THEN 1 ELSE 0 END AS birko_primary " +
                "FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id " +
                "WHERE c.object_id = OBJECT_ID('{0}')",
                RelationLiteral(tableName));

        protected override StoredColumn ReadStoredColumn(DbDataReader reader)
            => new StoredColumn(
                reader.GetString(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? (long?)null : Convert.ToInt64(reader.GetValue(2)),
                reader.IsDBNull(3) ? (int?)null : Convert.ToInt32(reader.GetValue(3)),
                reader.IsDBNull(4) ? (int?)null : Convert.ToInt32(reader.GetValue(4)));

        /// <summary>
        /// Renders a <c>sys.columns</c> row into <see cref="ConvertType"/>'s vocabulary.
        /// </summary>
        /// <remarks>
        /// <para>
        /// ⚠ <b><c>max_length</c> is in BYTES, and for an <c>N</c>-prefixed type that is twice the
        /// declared character count.</b> So a column declared <c>NVARCHAR(255)</c> reports 510, and
        /// halving it is what makes the comparison against <c>ConvertType</c>'s <c>NVARCHAR(255)</c>
        /// meaningful. Getting this wrong would report every bounded string column as drifted — a
        /// false positive on every entity, which is worse than the hole (see § Conventions'
        /// <c>PredicateScope</c> rule: a false refusal breaks working code).
        /// </para>
        /// <para>
        /// <c>-1</c> is MAX for both the <c>N</c> and non-<c>N</c> forms and must not be halved.
        /// </para>
        /// </remarks>
        protected override string RenderStoredType(StoredColumn column)
        {
            var name = (column.TypeName ?? string.Empty).ToUpperInvariant();

            switch (name)
            {
                case "NVARCHAR":
                case "NCHAR":
                    return column.Size == -1
                        ? string.Format("{0}(MAX)", name)
                        : string.Format("{0}({1})", name, (column.Size ?? 0) / 2);
                case "VARCHAR":
                case "CHAR":
                case "VARBINARY":
                case "BINARY":
                    return column.Size == -1
                        ? string.Format("{0}(MAX)", name)
                        : string.Format("{0}({1})", name, column.Size ?? 0);
                case "DECIMAL":
                case "NUMERIC":
                    return column.Precision != null && column.Scale != null
                        ? string.Format("{0}({1},{2})", name, column.Precision, column.Scale)
                        : name;
                default:
                    return name;
            }
        }

        public override string ConvertType(DbType type, AbstractField field)
        {
            // TASK-1094 (the user's decision): NVARCHAR(MAX), with an ISJSON check added by FieldDefinition. The native
            // json type exists only in SQL Server 2025 / Azure SQL.
            if (field is JsonColumnField) return "NVARCHAR(MAX)";
            switch (type)
            {
                case DbType.VarNumeric:
                case DbType.Decimal:
                    // TASK-512: a bare DECIMAL is DECIMAL(18,0) here — 7.5 was stored as 8.
                    return BoundedDecimalType(field);
                case DbType.Double:
                    return "FLOAT";
                case DbType.Currency:
                    return "Money";
                case DbType.Boolean:
                    return "BIT";
                case DbType.Time:
                    return "TIME";
                case DbType.Date:
                    return "DATE";
                case DbType.DateTime:
                case DbType.DateTime2:
                    // DbType.DateTime previously mapped to DATE, silently truncating time-of-day on
                    // every DateTime column. Map to DATETIME2 (SQL Server's full-precision type) so
                    // timestamped/audit fields keep their time component (CR-H086).
                    return "DATETIME2";
                case DbType.DateTimeOffset:
                    return "DateTimeOffset";
                case DbType.Int16:
                case DbType.UInt16:
                    return "SMALLINT";
                case DbType.UInt32:
                case DbType.Int32:
                    return "INT";
                case DbType.Int64:
                case DbType.UInt64:
                    return "BIGINT";
                case DbType.Single:
                    // A C# float grouped with SByte/Byte generated a TINYINT (0-255) column,
                    // truncating the value and dropping negatives/fractions. REAL is SQL Server's
                    // 4-byte single-precision float (CR-H087).
                    return "REAL";
                case DbType.SByte:
                case DbType.Byte:
                    return "TINYINT";
                case DbType.Xml:
                    return "XML";
                case DbType.Object:
                case DbType.Binary:
                    // BINARY with no length defaults to BINARY(1) in SQL Server, truncating any
                    // blob/serialized object to a single byte. Use VARBINARY(MAX) (CR-M137).
                    //
                    // TASK-266 — the same three-way choice the string arm below makes, for the same
                    // reason: VARBINARY(MAX) cannot be an index key. Measured on 16.0.4265.3, an inline
                    // UNIQUE over it raises Msg 1919 + Msg 1750 and is NOT catchable by TRY/CATCH, so the
                    // entire CREATE TABLE aborts; VARBINARY(255) and even VARBINARY(901) are fine, the real
                    // ceiling being the 1700-byte nonclustered key rather than 900.
                    //
                    // Gated on `field is BinaryField` because DbType.Object shares this arm on all four
                    // connectors, and a serialized object has no business carrying a byte width.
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
                    return "VARBINARY(MAX)";
                case DbType.Guid:
                    return "UNIQUEIDENTIFIER";
                case DbType.String:
                case DbType.StringFixedLength:
                case DbType.AnsiString:
                case DbType.AnsiStringFixedLength:
                default:
                    if (field is { TextLength: int textLength }) // TASK-268: a CharField's length, a TimeOnly's 8
                    {
                        return string.Format("NVARCHAR({0})", textLength);
                    }
                    // TASK-257: an unlengthed string used to become TEXT here, and TEXT is unusable in a
                    // predicate on SQL Server -- parameters bind as nvarchar, so every comparison is a type
                    // clash. Measured on 2022 (16.0.4265.3) against a TEXT column:
                    //
                    //   `= @p` / `<> @p` / `IN (@p)`  -> Msg 402  "The data types text and nvarchar are
                    //                                             incompatible in the equal to operator"
                    //   LOWER(col)                    -> Msg 8116
                    //   ORDER BY col / GROUP BY col   -> Msg 306
                    //   SELECT DISTINCT col           -> Msg 421
                    //   CREATE INDEX / inline UNIQUE  -> Msg 1919
                    //   LIKE @p / IS NULL             -> legal, the only two that worked
                    //
                    // So a plain `public string Name { get; set; }` -- the common consumer shape, present on
                    // essentially every consumer entity -- made every Find/Count/DeleteWhere predicate and
                    // every SortBy over that column throw. NVARCHAR(MAX) fixes all of it (measured: all six
                    // refused operations above succeed) and is not deprecated, which TEXT is.
                    //
                    // MAX rather than a bounded default: TEXT accepts 2GB writes today and only READS failed,
                    // so any bounded default would start refusing values the same code stored yesterday. It
                    // also keeps MSSql in step with SQLite TEXT / PostgreSQL TEXT / MySQL LONGTEXT, all
                    // unbounded -- the CR-M137 VARBINARY(MAX) arm above was chosen for the same reason.
                    // `field == null` first so this stays null-tolerant: every other arm here uses an `is`
                    // pattern that is simply false for null, and the pre-TASK-257 code returned a type for a
                    // null field rather than throwing. SqLite and PostgreSQL are still null-tolerant, so a
                    // bare `!field.IsInIndexKey` would make this the only provider that NREs on public
                    // surface the tests exercise deliberately.
                    else if (field == null || !field.IsInIndexKey)
                    {
                        return "NVARCHAR(MAX)";
                    }
                    // An index KEY cannot be a MAX type on SQL Server at all -- measured, an index over
                    // NVARCHAR(MAX) raises the *same* Msg 1919 as TEXT does, so the MAX change alone would
                    // have left every declared index over an unlengthed string exactly as broken. Worse for
                    // UNIQUE/PRIMARY KEY, which FieldDefinition emits as inline column constraints: those
                    // took down the whole CREATE TABLE, not just an index.
                    //
                    // IsInIndexKey, not IsIndexed, precisely because of that: LoadIndexes marks only
                    // [IndexedField]/[CompositeIndex] columns, never a [UniqueField] or [PrimaryField] one.
                    //
                    // 255 matches MySQL's IndexedStringColumnLength deliberately -- a value that indexes on
                    // one server must index on the other, since the same model runs on both. The real ceiling
                    // is SQL Server's key limit (1700 bytes nonclustered / 900 clustered = 850 / 450 chars at
                    // 2 bytes each), not this number; raise it in a derived connector if a consumer genuinely
                    // indexes longer values. Prefix indexes are not available here, so a bounded column is
                    // the only option -- and it refuses an over-long write loudly rather than silently
                    // weakening a UNIQUE constraint, which is the TASK-248 trade.
                    else
                    {
                        return string.Format("NVARCHAR({0})", IndexedStringColumnLength);
                    }
            }
        }

        /// <summary>
        /// T-SQL is <c>ALTER TABLE t ADD col …</c>; <c>ADD COLUMN</c> is Msg 156 (TASK-510, measured on 2022).
        /// </summary>
        public override string AddColumnClause => "ADD";

        /// <summary>
        /// T-SQL has no <c>RENAME COLUMN</c>: <c>sp_rename</c> takes the column as <c>[table].[column]</c> in a literal and the
        /// new name as a plain literal (a bracketed one would become part of the name) (TASK-633).
        /// </summary>
        public override string RenameColumnSql(string table, string from, string to, bool quoteColumns)
            => "EXEC sp_rename N'" + Birko.Data.SQL.SqlLiteral.EscapeLiteral(TableIdentifier(table) + "." + Column(from, quoteColumns))
               + "', N'" + Birko.Data.SQL.SqlLiteral.EscapeLiteral(to) + "', N'COLUMN'";

        /// <summary>
        /// TASK-1027: a <c>[UtcField]</c> column still <c>DATETIME2</c> / <c>DATETIME</c> becomes <c>DATETIMEOFFSET</c>. SQL
        /// Server gives each value offset +00:00, which is the instant the field already reads; nullability is restated, as
        /// <c>ALTER COLUMN</c> requires.
        /// </summary>
        protected override string? UtcInstantColumnSql(string table, string column, Birko.Data.SQL.Fields.UtcDateTimeField field, string? storedType)
            => storedType is "DATETIME2" or "DATETIME"
                ? "ALTER TABLE " + TableIdentifier(table) + " ALTER COLUMN " + QuoteIdentifier(column) + " DATETIMEOFFSET"
                  + (field.IsNotNull ? " NOT NULL" : " NULL")
                : null;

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
                // TASK-275 — a nullable unique column carries its constraint as a partial unique index
                // instead, because an inline UNIQUE treats NULLs as equal here (Msg 2627) and cannot
                // take a predicate (Msg 156).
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
                    result.AppendFormat(" IDENTITY(1,1)");
                }

                // TASK-1094: invalid JSON is refused, as PostgreSQL's jsonb and MySQL's JSON refuse it. A NULL passes
                // (ISJSON(NULL) is NULL, which a CHECK accepts). Column bare, as every column identifier (rule 17).
                if (field is JsonColumnField)
                {
                    result.AppendFormat(" CHECK (ISJSON({0}) = 1)", field.Name);
                }
            }
            return result.ToString();
        }

        /// <summary>
        /// <b>True.</b> SQL Server defines <c>OFFSET</c>/<c>FETCH</c> as part of the <c>ORDER BY</c> clause,
        /// so a limited read with no sort is a syntax error (TASK-278).
        /// </summary>
        public override bool RequiresOrderByForPaging => true;

        /// <summary>
        /// TASK-833: SQL Server takes at most 2100 parameters in one request, and <c>sp_executesql</c>, which a
        /// parameterised <c>SqlCommand</c> becomes, takes 2 of them for the statement text and the parameter list, so a
        /// command may bind 2098. Measured by <c>InListChunkingLiveTests</c>: 2098 binds, 2099 fails.
        /// </summary>
        public override int MaxCommandParameters => 2098;

        /// <inheritdoc />
        public override bool SupportsSchemas => true;

        /// <summary>
        /// The <c>OBJECT_ID('…')</c> argument for a logical table: the rendered relation when it has a schema, else the bare
        /// name exactly as before, so a model without one keeps its byte-identical statements (TASK-272).
        /// </summary>
        private string ObjectIdLiteral(string table)
            => PhysicalTable(table).Schema == null ? SqlLiteral.EscapeLiteral(table) : SqlLiteral.EscapeLiteral(TableIdentifier(table));

        /// <inheritdoc />
        /// <remarks>CREATE SCHEMA must be the only statement of its batch, hence EXEC (TASK-272).</remarks>
        protected override string? EnsureSchemaSql(string schema)
            => "IF SCHEMA_ID(N'" + Birko.Data.SQL.SqlLiteral.EscapeLiteral(schema) + "') IS NULL EXEC(N'CREATE SCHEMA "
               + Birko.Data.SQL.SqlLiteral.EscapeLiteral(QuoteIdentifier(schema)) + "')";

        /// <summary>
        /// T-SQL paging: <c>OFFSET n ROWS FETCH NEXT m ROWS ONLY</c>, with the <c>OFFSET</c> always present.
        /// </summary>
        /// <remarks>
        /// TASK-278. This used to emit <c>OFFSET</c> only when the caller supplied one, which made every
        /// limited read with no offset invalid — measured on SQL Server 2022 as
        /// <c>Msg 153: Invalid usage of the option NEXT in the FETCH statement</c>. That is the common case:
        /// <c>ReadFirstAsync</c> goes through <c>ReadCoreAsync</c> with <c>limit: 1</c> and no offset, so the
        /// single-row read this framework's own guide recommends could not work on this provider at all.
        /// <para>
        /// <c>FETCH</c> has no standalone form in T-SQL, so the fix is to default the offset to 0 rather
        /// than to omit the clause. The required <c>ORDER BY</c> is handled by
        /// <see cref="AbstractConnectorBase.RequiresOrderByForPaging"/> at the one place that knows whether
        /// the caller supplied a sort.
        /// </para>
        /// <para>
        /// <c>TOP (n)</c> was the alternative for the no-offset case — it needs no sort — and was not taken:
        /// it lives in the SELECT list rather than in this tail, so it would mean a second insertion point
        /// and two code paths for one feature, while still needing the OFFSET form (and therefore the sort)
        /// whenever an offset is present.
        /// </para>
        /// </remarks>
        public override string LimitOffsetDefinition(DbCommand command, int? limit = null, int? offset = null)
        {
            if (limit == null && offset == null)
            {
                return string.Empty;
            }

            var result = new StringBuilder();
            result.Append(" OFFSET @OFFSET ROWS");
            AddParameter(command, "@OFFSET", offset ?? 0);
            if (limit == null)
            {
                return result.ToString(); // TASK-151 (SH-M403): an offset alone; T-SQL allows OFFSET without FETCH.
            }
            result.Append(" FETCH NEXT @LIMIT ROWS ONLY");
            AddParameter(command, "@LIMIT", limit.Value);
            return result.ToString();
        }

        /// <inheritdoc />
        protected override DbParameter CreateParameter(DbCommand command, string name, object? value)
        {
            var parameter = base.CreateParameter(command, name, value);
            // TASK-656 (rule 28): SqlClient infers SqlDbType.DateTime for a DateTime, and a datetime parameter is
            // rounded to ~3.33 ms before it reaches the DATETIME2 column (measured: ...56.1234567 stored as
            // ...56.1233333, and a filter on the exact value matched nothing). DATETIME2 carries every tick; against a
            // legacy datetime column the server converts it as before.
            if (value is DateTime)
            {
                ((SqlParameter)parameter).SqlDbType = System.Data.SqlDbType.DateTime2;
            }
            return parameter;
        }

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
                    // TASK-272: OBJECT_ID over the qualified name. sys.tables by name ignored the schema, so a table of the
                    // same name in dbo suppressed the create of reporting.evts.
                    "IF OBJECT_ID(N'" + SqlLiteral.EscapeLiteral(TableIdentifier(name)) + "', N'U') IS NULL "
                    + "CREATE TABLE "
                    + TableIdentifier(name)
                    + " ("
                    + string.Join(", ", fields.Where(x => !string.IsNullOrEmpty(x)))
                    + ")";
            }, (command) =>
            {
                command.ExecuteNonQuery();
            }, true, inOwnTransaction: false);
        }

        /// <summary>
        /// MSSql has no <c>IF NOT EXISTS</c> on <c>CREATE INDEX</c>, so the conditional form is synthesised
        /// with a <c>sys.indexes</c> guard.
        /// </summary>
        /// <remarks>
        /// TASK-245 — when <paramref name="conditional"/> is false the guard is omitted, so an
        /// already-present index raises rather than being skipped. That is what makes
        /// <c>CreateIndexes(..., throwIfExists: true)</c> mean the same thing here as on every other
        /// provider instead of being silently ignored.
        /// <para>
        /// Column identifiers stay bracket-quoted here, deliberately unlike the base (which emits them bare
        /// for PostgreSQL's sake). MSSql resolves either spelling — its identifiers are case-insensitive
        /// under the default collation — so there is no defect to fix and no live MSSql measurement backing
        /// a change. Note the guard matches on index <b>name</b> only, so a same-name index over different
        /// columns is skipped; that matches MySQL 1061 and PostgreSQL's own IF NOT EXISTS.
        /// </para>
        /// </remarks>
        public override string CreateIndexSql(string tableName, Tables.IndexDefinition index, bool conditional = true)
        {
            var columns = string.Join(", ", index.Columns.Select(c =>
                QuoteIdentifier(c.ColumnName) + (c.IsDescending ? " DESC" : "")));

            var indexName = SqlLiteral.EscapeLiteral(index.Name);
            var unique = index.Unique ? "UNIQUE " : "";
            // TASK-273 — the filtered tail belongs to the CREATE, so it is appended before the guard is
            // prefixed: both the conditional and the plain form must carry it. Measured on SQL Server 2022:
            // the guarded filtered create runs, and sys.indexes then reports
            // has_filter=True filter=([DeletedAt] IS NULL).
            var create = $"CREATE {unique}INDEX {QuoteIdentifier(index.Name)} ON {TableIdentifier(tableName)} ({columns})"
                       + IndexPredicateClause(index);
            if (!conditional)
            {
                return create;
            }
            // TASK-272: OBJECT_ID over the qualified relation, so the guard asks about the table the index goes on.
            return $"IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name='{indexName}' AND object_id=OBJECT_ID('{ObjectIdLiteral(tableName)}')) "
                 + create;
        }

        /// <summary>
        /// Predicate columns are bracket-quoted here, matching this override's key-column list rather than
        /// the base's bare spelling (TASK-273).
        /// </summary>
        /// <remarks>
        /// The base emits columns bare because PostgreSQL case-folds an unquoted identifier and
        /// <c>CreateTable</c> creates them that way; MSSql resolves either spelling under its
        /// case-insensitive default collation, and this class already quotes its key columns deliberately.
        /// Splitting the two here — quoted keys, bare predicate — would be the one place in the framework
        /// where an index's own column list disagrees with itself.
        /// </remarks>
        protected override string PredicateColumn(string columnName) => QuoteIdentifier(columnName);

        public override string DropIndexSql(string tableName, Tables.IndexDefinition index)
        {
            var indexName = SqlLiteral.EscapeLiteral(index.Name);
            return $"IF EXISTS (SELECT * FROM sys.indexes WHERE name='{indexName}' AND object_id=OBJECT_ID('{ObjectIdLiteral(tableName)}')) "
                 + $"DROP INDEX {QuoteIdentifier(index.Name)} ON {TableIdentifier(tableName)}";
        }

        #region Native Bulk Operations

        /// <summary>
        /// TASK-1094's merge gate: SqlBulkCopy skips CHECK constraints unless told, and then marks them untrusted, so a table
        /// with a [JsonField] (its ISJSON check) is bulk-copied with <see cref="SqlBulkCopyOptions.CheckConstraints"/>.
        /// </summary>
        private static SqlBulkCopyOptions JsonCheckOption(IEnumerable<AbstractField> fields)
            => fields.Any(f => f is JsonColumnField) ? SqlBulkCopyOptions.CheckConstraints : SqlBulkCopyOptions.Default;

        /// <summary>
        /// TASK-1094's merge gate: a [JsonField] column carries an unnamed ISJSON check, and SQL Server refuses to drop a
        /// column a constraint depends on (Msg 5074). The column's check is found by name and dropped first, in one batch,
        /// whatever field is passed — a migration drops a former [JsonField] through a plain field (SqlSchemaBuilder.DropField);
        /// with no check it is a no-op. The table and column reach the catalogue as string values (rule 19), through the
        /// connector's producers.
        /// </summary>
        public override string DropColumnSql(string tableName, AbstractField field)
        {
            var drop = base.DropColumnSql(tableName, field);
            return "DECLARE @ck sysname = (SELECT TOP 1 cc.name FROM sys.check_constraints cc "
                 + "JOIN sys.columns c ON c.object_id = cc.parent_object_id AND c.column_id = cc.parent_column_id "
                 + "WHERE cc.parent_object_id = OBJECT_ID(N'" + ObjectIdLiteral(tableName) + "') "
                 + "AND c.name = N'" + CatalogueNameLiteral(field.Name) + "'); "
                 + "DECLARE @drop nvarchar(max) = N'ALTER TABLE " + Birko.Data.SQL.SqlLiteral.EscapeLiteral(TableIdentifier(tableName))
                 + " DROP CONSTRAINT ' + QUOTENAME(@ck); "
                 + "IF @ck IS NOT NULL EXEC(@drop); "
                 + drop;
        }

        /// <summary>What <c>OnExecute</c> receives for a <see cref="SqlBulkCopy"/> (TASK-875): the <c>INSERT BULK</c> statement
        /// SqlClient sends, naming the table and the columns. The rows travel as data after it.</summary>
        private static string BulkCopyStatement(string destination, DataTable dataTable)
            => "INSERT BULK " + destination + " (" + string.Join(", ", dataTable.Columns.Cast<DataColumn>().Select(c => c.ColumnName)) + ")";

        public void BulkInsert(Type type, IEnumerable<object> models)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);

            var fields = table.Fields.Select(f => f.Value).Where(f => !f.IsAutoincrement).ToList();
            var dataTable = BuildDataTable(table.Name, fields, models);

            // A bulk write must JOIN an open boundary on this database rather than open a second connection.
            // On MSSql two connections are perfectly legal, so before this the copy committed independently
            // and SURVIVED the owner's rollback with no error anywhere — the quiet half of the defect.
            //
            // SqlBulkCopy enlists in an external transaction ONLY through the
            // SqlBulkCopy(SqlConnection, SqlBulkCopyOptions, SqlTransaction) overload. That third argument
            // was null, which is exactly why the copy escaped; handing it the boundary's transaction is the
            // whole fix, and the boundary's commit is then what makes the rows durable.
            //
            // TableLock is KEPT when this owns the connection and DROPPED when participating. A bulk-update
            // (BU) table lock taken by a standalone copy is released as soon as that copy ends; taken inside
            // somebody else's boundary it is held until THEIR commit, serialising every other writer against
            // the table for the whole life of a transaction that never asked for it. The standalone fast
            // path is unchanged.
            //
            // RunBulkOnConnection rather than RunBulk: SqlBulkCopy carries its own atomicity and ran with no
            // enclosing transaction here, so the owned path is left exactly as it was.
            RunBulkOnConnection("BulkInsert into " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqlConnection)dbConnection;
                try
                {
                    var options = (owned ? SqlBulkCopyOptions.TableLock : SqlBulkCopyOptions.Default) | JsonCheckOption(fields);
                    using var bulkCopy = new SqlBulkCopy(connection, options, (SqlTransaction?)dbTransaction);
                    bulkCopy.DestinationTableName = TableIdentifier(table.Name);
                    foreach (DataColumn col in dataTable.Columns)
                    {
                        bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                    }
                    // TASK-875: SqlBulkCopy sends INSERT BULK and then the rows as data, so the text has no values.
                    AnnounceStatement(BulkCopyStatement(bulkCopy.DestinationTableName, dataTable));
                    bulkCopy.WriteToServer(dataTable);
                }
                catch (Exception ex)
                {
                    InitException(ex, "BulkInsert into " + table.Name);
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
            var dataTable = BuildDataTable(table.Name, fields, models);

            // Joins an open boundary instead of opening a second connection, and enlists the copy in it via
            // the SqlTransaction overload — see BulkInsert above for why TableLock is owned-path only.
            await RunBulkOnConnectionAsync("BulkInsertAsync into " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqlConnection)dbConnection;
                try
                {
                    var options = (owned ? SqlBulkCopyOptions.TableLock : SqlBulkCopyOptions.Default) | JsonCheckOption(fields);
                    using var bulkCopy = new SqlBulkCopy(connection, options, (SqlTransaction?)dbTransaction);
                    bulkCopy.DestinationTableName = TableIdentifier(table.Name);
                    foreach (DataColumn col in dataTable.Columns)
                    {
                        bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                    }
                    AnnounceStatement(BulkCopyStatement(bulkCopy.DestinationTableName, dataTable));
                    await bulkCopy.WriteToServerAsync(dataTable, ct).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    InitException(ex, "BulkInsertAsync into " + table.Name);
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

            // A bulk write must JOIN an open boundary on this database rather than open a second connection.
            // On MSSql two connections are perfectly legal, so before this the statements committed on their
            // own transaction and SURVIVED the owner's rollback with no error anywhere. retryWhenOwned: false
            // keeps the own-connection path exactly as it shipped; it never retried.
            //
            // CR-L179 kept Open()/BeginTransaction() inside the try so an open failure routed through
            // InitException. Acquiring the connection is now the shared helper's job — which is what gives
            // "am I inside a boundary" a single producer — so an open failure propagates raw instead of
            // wrapped in Exception(commandText, ex). Nothing is swallowed either way: ReportCommandException
            // rethrows for anything but "Invalid object name", which an open failure is not. It also puts the
            // bulk path in step with the framework's single-command path, whose RunCommandTransaction has
            // always opened outside its try.
            var unmatched = new List<object>();
            RunBulk("BulkUpdate " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqlConnection)dbConnection;
                var transaction = (SqlTransaction)dbTransaction;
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

                    // NOT command.Prepare(): SqlCommand will not prepare a parameter without an explicit type (it threw on
                    // the first row, TASK-555), and SQL Server caches the plan of a repeated parameterised statement itself.
                    // TASK-854 (rule 28): every value is bound per row through AddParameter, so CreateParameter types it
                    // (DATETIME2 for a DateTime, TASK-656) on the first row and on every re-bind (TASK-852). The placeholders
                    // this replaced, `new SqlParameter(name, DBNull.Value)` with `.Value` assigned per row, let SqlClient
                    // infer datetime: a written DateTime was rounded to ~3.33 ms and a DateTime key matched no row (measured).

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

            // Joins an open boundary instead of opening a second connection — see BulkUpdate above, including
            // why CR-L179's in-try acquisition does not survive the move to the shared helper.
            var unmatched = new List<object>();
            await RunBulkAsync("BulkUpdateAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqlConnection)dbConnection;
                var transaction = (SqlTransaction)dbTransaction;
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

                    // NOT command.Prepare(): SqlCommand will not prepare a parameter without an explicit type (it threw on
                    // the first row, TASK-555), and SQL Server caches the plan of a repeated parameterised statement itself.
                    // TASK-854 (rule 28): every value is bound per row through AddParameter, so CreateParameter types it
                    // (DATETIME2 for a DateTime, TASK-656) on the first row and on every re-bind (TASK-852). The placeholders
                    // this replaced, `new SqlParameter(name, DBNull.Value)` with `.Value` assigned per row, let SqlClient
                    // infer datetime: a written DateTime was rounded to ~3.33 ms and a DateTime key matched no row (measured).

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

            // Joins an open boundary instead of opening a second connection — see BulkUpdate above, including
            // why CR-L179's in-try acquisition does not survive the move to the shared helper.
            RunBulk("BulkDelete " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqlConnection)dbConnection;
                var transaction = (SqlTransaction)dbTransaction;
                string? commandText = null;
                    try
                    {
                        using var command = connection.CreateCommand();
                        command.Transaction = transaction;

                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "DELETE FROM " + TableIdentifier(table.Name)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    // NOT command.Prepare(): SqlCommand will not prepare a parameter without an explicit type (it threw on
                    // the first row, TASK-555), and SQL Server caches the plan of a repeated parameterised statement itself.
                    // TASK-854 (rule 28): every value is bound per row through AddParameter, so CreateParameter types it
                    // (DATETIME2 for a DateTime, TASK-656) on the first row and on every re-bind (TASK-852). The placeholders
                    // this replaced, `new SqlParameter(name, DBNull.Value)` with `.Value` assigned per row, let SqlClient
                    // infer datetime: a written DateTime was rounded to ~3.33 ms and a DateTime key matched no row (measured).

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

            // Joins an open boundary instead of opening a second connection — see BulkUpdate above, including
            // why CR-L179's in-try acquisition does not survive the move to the shared helper.
            await RunBulkAsync("BulkDeleteAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (SqlConnection)dbConnection;
                var transaction = (SqlTransaction)dbTransaction;
                string? commandText = null;
                    try
                    {
                        using var command = connection.CreateCommand();
                        command.Transaction = transaction;

                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "DELETE FROM " + TableIdentifier(table.Name)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    // NOT command.Prepare(): SqlCommand will not prepare a parameter without an explicit type (it threw on
                    // the first row, TASK-555), and SQL Server caches the plan of a repeated parameterised statement itself.
                    // TASK-854 (rule 28): every value is bound per row through AddParameter, so CreateParameter types it
                    // (DATETIME2 for a DateTime, TASK-656) on the first row and on every re-bind (TASK-852). The placeholders
                    // this replaced, `new SqlParameter(name, DBNull.Value)` with `.Value` assigned per row, let SqlClient
                    // infer datetime: a written DateTime was rounded to ~3.33 ms and a DateTime key matched no row (measured).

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

        private DataTable BuildDataTable(string tableName, IList<AbstractField> fields, IEnumerable<object> models)
        {
            var dataTable = new DataTable(tableName);
            foreach (var field in fields)
            {
                var colType = DbTypeToClrType(field.Type);
                dataTable.Columns.Add(field.Name, colType);
            }

            foreach (var model in models)
            {
                var row = dataTable.NewRow();
                foreach (var field in fields)
                {
                    var value = JsonText.Unwrap(field.Write(model)); // TASK-1094: a DataTable column takes the text
                    row[field.Name] = value ?? DBNull.Value;
                }
                dataTable.Rows.Add(row);
            }

            return dataTable;
        }

        #endregion
    }
}
