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
using PostgreSqlSettings = Birko.Data.SQL.PostgreSQL.Stores.PostgreSqlSettings;
using Npgsql;
using NpgsqlTypes;
using PasswordSettings = Birko.Configuration.PasswordSettings;
using RemoteSettings = Birko.Configuration.RemoteSettings;

namespace Birko.Data.SQL.Connectors
{
    /// <summary>
    /// PostgreSQL database connector.
    /// </summary>
    public partial class PostgreSQLConnector : AbstractAsyncConnector
    {
        /// <summary>
        /// Initializes a new instance of the PostgreSQLConnector class.
        /// </summary>
        /// <param name="settings">The remote settings for connection.</param>
        public PostgreSQLConnector(RemoteSettings settings) : base(settings)
        {
        }

        /// <summary>
        /// PostgreSQL folds an unquoted identifier to lower case. See
        /// <see cref="AbstractConnectorBase.FoldsUnquotedIdentifiers"/> for what depends on this — in short,
        /// a name that reaches SQL as a string <i>value</i> rather than as an identifier is never folded by
        /// the parser, so it must arrive pre-folded to match the catalogue.
        /// </summary>
        /// <remarks>
        /// Inherited by <c>TimescaleDBConnector</c>, which is where TASK-472 measured the consequence.
        /// </remarks>
        public override bool FoldsUnquotedIdentifiers => true;

        /// <summary>
        /// TASK-833: 65535, the protocol's ceiling (a Bind message counts its parameters in 16 bits), which Npgsql enforces
        /// before sending. Inherited by <c>TimescaleDBConnector</c>.
        /// </summary>
        public override int MaxCommandParameters => 65535;

        /// <summary>
        /// TASK-826 — a numeric division keeps about 16 significant digits; a dividend with scale 28 makes the quotient
        /// keep 28 decimals, as many as C#'s decimal.
        /// </summary>
        public override string ComputedDivide(string left, string right)
            => "(CAST(" + left + " AS NUMERIC(60,28)) / " + right + ")";

        /// <summary>TASK-869 — the portable fragment with this rounding, and an exact ordinal string comparison.</summary>
        protected override Conditions.SqlValueFragmentDialect FragmentDialect
            => _postgreSqlFragmentDialect ??= new PostgreSqlValueFragmentDialect(ComputedRound);

        private PostgreSqlValueFragmentDialect? _postgreSqlFragmentDialect;

        /// <inheritdoc />
        public override bool SupportsSchemas => true;

        /// <inheritdoc />
        protected override string? EnsureSchemaSql(string schema) => "CREATE SCHEMA IF NOT EXISTS " + QuoteIdentifier(schema);

        /// <summary>
        /// A refused statement aborts the transaction: later statements fail with <c>25P02</c> until rollback (measured,
        /// TASK-685). So a retryable write runs inside a savepoint here (TASK-694).
        /// </summary>
        public override bool AbortsTransactionOnError => true;

        /// <summary>
        /// Detects PostgreSQL transient errors: deadlocks (40P01), serialization failures (40001),
        /// connection exceptions (08xxx), insufficient resources (53xxx), operator intervention (57xxx).
        /// </summary>
        /// <inheritdoc />
        public override bool IsUniqueViolationException(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is PostgresException pgEx)
                    return pgEx.SqlState == "23505"; // unique_violation
            }
            return false;
        }

        /// <summary>
        /// TASK-305: 40001 serialization_failure and 40P01 deadlock_detected — PostgreSQL aborts the transaction, so it
        /// applied nothing. The rest of class 40 and classes 08, 53 and 57 are transient but do not say that (a
        /// connection lost during COMMIT may have committed), so they are not here.
        /// </summary>
        public override bool IsNotAppliedException(Exception ex)
            => ex is PostgresException { SqlState: "40001" or "40P01" };

        public override bool IsTransientException(Exception ex)
        {
            if (base.IsTransientException(ex)) return true;
            // PostgresException derives from NpgsqlException, so a single pattern-test suffices (CR-L188).
            if (ex is PostgresException pgEx)
            {
                var code = pgEx.SqlState;
                if (code != null)
                {
                    // Class 08 — Connection Exception
                    if (code.StartsWith("08")) return true;
                    // Class 40 — Transaction Rollback (deadlock, serialization failure)
                    if (code.StartsWith("40")) return true;
                    // Class 53 — Insufficient Resources (disk full, out of memory, too many connections)
                    if (code.StartsWith("53")) return true;
                    // Class 57 — Operator Intervention (crash recovery, cannot connect now)
                    if (code.StartsWith("57")) return true;
                }
            }
            // Npgsql wrapper exceptions (broken connection)
            if (ex is NpgsqlException && ex.InnerException is System.IO.IOException) return true;
            return false;
        }

        /// <summary>
        /// PostgreSQL phrases a missing table/relation as 'relation "x" does not exist' (SQLSTATE 42P01).
        /// Adds that to the base SQLite match so the reader yields an empty result rather than faulting.
        /// <para>
        /// <b>TASK-211 narrowed this on both axes, because a reader that answers "no rows" to an error is
        /// a wrong answer, not a degraded one.</b> It used to accept any <c>42P01</c> plus a bare
        /// <c>Message.Contains("does not exist")</c>. Both are wider than the name:
        /// </para>
        /// <list type="bullet">
        /// <item><c>42P01</c> (<i>undefined_table</i>) is also what PostgreSQL raises for
        /// <c>missing FROM-clause entry for table "x"</c> — an error about the STATEMENT, where the relation
        /// exists perfectly well. That is the exact error the framework's own qualifier defect produced, so
        /// the swallow hid the bug that produced it.</item>
        /// <item>the message catch-all additionally covered <c>42703</c> undefined <b>column</b>,
        /// <c>42883</c> undefined function and <c>42704</c> undefined object. Measured on 16.4:
        /// <c>SELECT NoSuchColumn FROM "OfPersons"</c> returned an empty result with no exception.</item>
        /// </list>
        /// <para>
        /// Now: the SQLSTATE is the primary key, and the message is consulted <b>only</b> to separate the two
        /// shapes that share <c>42P01</c>. The one case this is entitled to swallow — a relation that
        /// genuinely does not exist — still does, which the lazy create-on-first-use path and view-existence
        /// probing (CR-M149) depend on. The untyped fallback is kept for an exception that reaches here
        /// carrying only the wording (nothing in the framework produces one — <c>InitException</c> wraps and
        /// preserves the inner <see cref="PostgresException"/> — but it is a shipped contract with tests on
        /// it), narrowed from "does not exist" to PostgreSQL's <b>relation</b> phrasing, which is what makes
        /// it a missing-table signal rather than a missing-anything one.
        /// </para>
        /// </summary>
        public override bool IsMissingTableException(Exception ex)
        {
            if (base.IsMissingTableException(ex)) return true;

            var pgEx = FindPostgresException(ex);
            if (pgEx != null)
            {
                // The SQLSTATE decides, and it EXCLUDES rather than includes on the message. Keying the
                // positive case on English text would break lazy create-on-first-use against a server whose
                // `lc_messages` is not English — PostgreSQL localizes these — turning a missing table into a
                // thrown exception there and nowhere else. Excluding on text degrades the other way: on a
                // localized server the missing-FROM-clause shape is swallowed again, which is where this
                // started but is now only defence in depth, since the builders no longer emit it (TASK-211).
                if (pgEx.SqlState != "42P01") return false;
                return !pgEx.MessageText.Contains("missing FROM-clause entry", StringComparison.OrdinalIgnoreCase);
            }

            // 'relation "x" does not exist' — the missing-TABLE wording. A missing column reads
            // 'column "x" does not exist' and a missing function 'function x(...) does not exist', so
            // requiring "relation" is what separates the error this may swallow from the ones it may not.
            return ex.Message.Contains("relation", StringComparison.OrdinalIgnoreCase)
                && ex.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// TASK-293 — the relation name out of <c>relation "x" does not exist</c>.
        /// </summary>
        /// <remarks>
        /// Guarded by <see cref="IsMissingTableException"/> first, so the <c>42P01</c> shape that is about
        /// the <i>statement</i> rather than a missing relation
        /// (<c>missing FROM-clause entry for table "x"</c>) does not yield a name — otherwise this would
        /// hand back a table that exists perfectly well, which is the false positive the base method
        /// exists to remove.
        /// <para>
        /// The identifier is taken from between the double quotes rather than after a phrase, because
        /// PostgreSQL localises the prose in this message and never the identifier.
        /// </para>
        /// </remarks>
        public override string? MissingTableName(Exception ex)
        {
            var fromBase = base.MissingTableName(ex);
            if (!string.IsNullOrEmpty(fromBase)) return fromBase;

            if (!IsMissingTableException(ex)) return null;
            var pgEx = FindPostgresException(ex);
            return FirstQuotedToken(pgEx?.MessageText ?? ex.Message);
        }

        /// <summary>
        /// The <see cref="PostgresException"/> in an exception chain, if any. Npgsql wraps in some paths, and
        /// the message-substring test this replaced matched a wrapped exception by accident; walking the
        /// chain keeps that reachability without the false positives.
        /// </summary>
        private static PostgresException? FindPostgresException(Exception? ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is PostgresException pgEx) return pgEx;
            }
            return null;
        }

        /// <remarks>
        /// TASK-211 narrowed this from "any message containing 'does not exist'" to the typed classifier —
        /// the wide version is what let <c>CreateView</c> report success while creating nothing (TASK-209,
        /// whose first regression test passed against the unfixed code because of it). TASK-277 removed the
        /// remaining half: even a genuinely missing relation was answered with <c>DoInit()</c> and a
        /// <b>return</b>, so the statement was discarded and reported as successful. The shared
        /// <c>EnsureSchemaAndReport</c> ensures the schema and then reports the failure.
        /// </remarks>
        protected override void ReportCommandException(Exception ex, string? commandText)
            => EnsureSchemaAndReport(ex, commandText);

        /// <inheritdoc />
        public override DbConnection CreateConnection(PasswordSettings settings)
        {
            if (settings == null || string.IsNullOrEmpty(settings.Location) || string.IsNullOrEmpty(settings.Name))
            {
                throw new Exception("Invalid settings provided for PostgreSQL connection");
            }

            if (settings is PostgreSqlSettings pgSettings)
            {
                return new NpgsqlConnection(pgSettings.GetConnectionString());
            }

            if (settings is RemoteSettings remoteSettings)
            {
                // TASK-653: the same producer as PostgreSqlSettings. This path interpolated the credentials raw, and it
                // is the one a host registering plain RemoteSettings runs. A SqlSettings of another provider's subclass —
                // TimescaleDBSettings is the one in the framework — keeps its timeouts (TASK-164, SH-M289's PostgreSQL half).
                var sql = remoteSettings as Birko.Data.SQL.Stores.SqlSettings;
                return new NpgsqlConnection(PostgreSqlSettings.ComposeConnectionString(
                    remoteSettings.Location,
                    remoteSettings.Port > 0 ? remoteSettings.Port : 5432,
                    remoteSettings.UserName,
                    remoteSettings.Password,
                    remoteSettings.Name,
                    timeout: sql?.ConnectionTimeout,
                    commandTimeout: sql?.CommandTimeout,
                    remoteSettings.UseSecure));
            }

            throw new Exception("Invalid settings provided for PostgreSQL connection");
        }

        /// <inheritdoc />
        /// <summary>
        /// TASK-269 — PostgreSQL's column catalogue.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>format_type(atttypid, atttypmod)</c> rather than <c>information_schema.columns</c>: it
        /// renders the type <b>with its modifier</b> in one value — <c>numeric(18,2)</c>,
        /// <c>character varying(255)</c> — where the information-schema view splits the width into a
        /// separate column and reports the base type only. One value cannot disagree with itself.
        /// </para>
        /// <para>
        /// ⚠ <b><c>attnum &gt; 0 AND NOT attisdropped</c> is load-bearing.</b> <c>pg_attribute</c> holds
        /// the system columns (<c>ctid</c>, <c>xmin</c>, …) at negative <c>attnum</c> and keeps dropped
        /// columns as tombstones named <c>........pg.dropped.N........</c>. Without the filter every
        /// table reports six <see cref="SchemaDrift.ColumnDriftKind.Unexpected"/> columns it does not
        /// have, so the report is noise on every entity from the first run.
        /// </para>
        /// <para>
        /// The relation is resolved through <c>::regclass</c>, so the name is quoted as an identifier
        /// inside a literal — <see cref="AbstractConnectorBase.RegclassLiteral"/>, the producer
        /// § Conventions records under TASK-253. A bare name would fold and miss every PascalCase table
        /// this framework creates (TASK-472).
        /// </para>
        /// </remarks>
        /// <summary>The reader drift uses for this provider's stored indexes (TASK-622).</summary>
        protected override Birko.Data.SQL.IndexManagement.SqlIndexManager? CreateIndexManager() => new Birko.Data.SQL.PostgreSQL.IndexManagement.PostgreSqlIndexManager(this);

        /// <inheritdoc />
        protected override string UnboundedLimit => "ALL";

        /// <inheritdoc />
        // TASK-272: @tableName is the rendered relation (TableExistsArgument), so a schema-qualified table resolves.
        public override string? TableExistsSql => "SELECT COUNT(*) FROM pg_class WHERE oid = to_regclass(CAST(@tableName AS text)) AND relkind IN ('r', 'p')";

        /// <inheritdoc />
        public override object TableExistsArgument(string table) => TableIdentifier(table);

        protected override string? StoredColumnsSql(string tableName)
            => string.Format(
                "SELECT a.attname, format_type(a.atttypid, a.atttypmod), NOT a.attnotnull AS birko_nullable, " +
                "EXISTS (SELECT 1 FROM pg_index i WHERE i.indrelid = a.attrelid AND i.indisprimary AND a.attnum = ANY(i.indkey)) AS birko_primary " +
                "FROM pg_attribute a WHERE a.attrelid = '{0}'::regclass " +
                "AND a.attnum > 0 AND NOT a.attisdropped",
                RelationLiteral(tableName));

        /// <summary>
        /// TASK-1027: a <c>[UtcField]</c> column still <c>TIMESTAMP</c> becomes <c>TIMESTAMPTZ</c>, its values read as UTC
        /// (<c>AT TIME ZONE 'UTC'</c>), the instant the field already reads. Without the <c>USING</c> clause PostgreSQL would
        /// read them in the session's time zone.
        /// </summary>
        protected override string? UtcInstantColumnSql(string table, string column, Birko.Data.SQL.Fields.UtcDateTimeField field, string? storedType)
        {
            if (storedType != "TIMESTAMP") return null;
            var quoted = QuoteIdentifier(column);
            return "ALTER TABLE " + TableIdentifier(table) + " ALTER COLUMN " + quoted + " TYPE TIMESTAMPTZ USING " + quoted + " AT TIME ZONE 'UTC'";
        }

        /// <summary>
        /// TASK-1028 (the user's decision, 2026-12-28): a <c>[UtcField]</c> value is bound as <c>timestamptz</c>; written into a
        /// column still <c>timestamp</c> (TASK-1027's type change not applied), PostgreSQL converts it through the session's time
        /// zone, so on a non-UTC session the stored wall clock is shifted, with no error (measured, Europe/Bratislava: 00:30Z
        /// stored as 01:30). Refused there, naming the column and the repair (<see cref="UtcInstantColumnSql"/>). "UTC" is asked
        /// of the server, not matched by name: the session zone's offset is 0 in January and in July (so an alias such as
        /// <c>Etc/UCT</c> passes and <c>Europe/London</c>, 0 only in winter, does not).
        /// </summary>
        protected override string? UtcWriteRefusal(Birko.Data.SQL.Tables.Table table, IReadOnlyList<Birko.Data.SQL.Fields.UtcDateTimeField> utcFields)
        {
            var stored = StoredColumnTypes(table.Name);
            var wallClock = utcFields.Where(f => stored.TryGetValue(StoredColumnName(f.Name), out var type) && type == "TIMESTAMP").ToList();
            if (wallClock.Count == 0) return null;
            var offsets = ReadScalar("SELECT concat(EXTRACT(TIMEZONE FROM TIMESTAMPTZ '2026-01-15 12:00:00+00'), ',', "
                + "EXTRACT(TIMEZONE FROM TIMESTAMPTZ '2026-07-15 12:00:00+00'), ',', current_setting('TimeZone'))") as string;
            var parts = (offsets ?? string.Empty).Split(',');
            if (parts.Length >= 2 && parts[0] == "0" && parts[1] == "0") return null;
            var zone = parts.Length >= 3 ? parts[2] : "unknown";
            var repairs = string.Join("; ", wallClock.Select(f => UtcInstantColumnSql(table.Name, StoredColumnName(f.Name), f, "TIMESTAMP")));
            return $"Writes to \"{table.Name}\" are refused: [UtcField] column(s) {string.Join(", ", wallClock.Select(f => f.Name))} are still TIMESTAMP "
                + $"and this session's time zone is {zone}, so PostgreSQL would store each instant shifted by the zone's offset. "
                + $"Change the column type first (PlanRepair proposes it): {repairs}. Reads are unaffected.";
        }

        /// <summary>
        /// Canonicalises <c>format_type</c>'s spelling into <see cref="ConvertType"/>'s.
        /// </summary>
        /// <remarks>
        /// PostgreSQL reports its own preferred names, which are not the ones this framework emits:
        /// <c>character varying</c> for <c>VARCHAR</c>, <c>timestamp without time zone</c> for
        /// <c>TIMESTAMP</c> and <c>timestamp with time zone</c> for <c>TIMESTAMPTZ</c> (the TASK-263
        /// distinction — conflating them would hide a <c>[UtcField]</c> column that lost its opt-in).
        /// Both are the same type, so mapping is not normalising away a real difference; the modifier
        /// is preserved untouched, which is the part that matters.
        /// </remarks>
        protected override string RenderStoredType(StoredColumn column)
        {
            var value = (column.TypeName ?? string.Empty).Trim();

            // Split the modifier off so the base name can be mapped without disturbing the width.
            var paren = value.IndexOf('(');
            var baseName = (paren >= 0 ? value.Substring(0, paren) : value).Trim().ToUpperInvariant();
            var modifier = paren >= 0 ? value.Substring(paren) : string.Empty;

            switch (baseName)
            {
                case "CHARACTER VARYING": baseName = "VARCHAR"; break;
                case "CHARACTER": baseName = "CHAR"; break;
                case "TIMESTAMP WITHOUT TIME ZONE": baseName = "TIMESTAMP"; break;
                case "TIMESTAMP WITH TIME ZONE": baseName = "TIMESTAMPTZ"; break;
                case "TIME WITHOUT TIME ZONE": baseName = "TIME"; break;
                case "TIME WITH TIME ZONE": baseName = "TIMETZ"; break;
                case "INT4": baseName = "INTEGER"; break;
                case "INT8": baseName = "BIGINT"; break;
                case "INT2": baseName = "SMALLINT"; break;
                case "BOOL": baseName = "BOOLEAN"; break;
                case "FLOAT8": baseName = "DOUBLE PRECISION"; break;
                case "FLOAT4": baseName = "REAL"; break;
            }

            return baseName + modifier;
        }

        public override string ConvertType(DbType type, AbstractField field)
        {
            // TASK-1094: a [JsonField] is a JSONB column (its values are bound as jsonb, see CreateParameter).
            if (field is JsonColumnField) return "JSONB";
            switch (type)
            {
                case DbType.VarNumeric:
                case DbType.Decimal:
                    if (field is DecimalField decimalField && decimalField.Precision != null && decimalField.Scale != null)
                    {
                        return string.Format("NUMERIC({0},{1})", decimalField.Precision, decimalField.Scale);
                    }
                    else
                    {
                        return "NUMERIC";
                    }
                case DbType.Double:
                    return "DOUBLE PRECISION";
                case DbType.Currency:
                    return "MONEY";
                case DbType.Boolean:
                    return "BOOLEAN";
                case DbType.Time:
                    return "TIME";
                case DbType.Date:
                    return "DATE";
                case DbType.DateTime:
                case DbType.DateTime2:
                    return "TIMESTAMP";
                case DbType.DateTimeOffset:
                    return "TIMESTAMPTZ";
                case DbType.Int16:
                case DbType.UInt16:
                    return "SMALLINT";
                case DbType.UInt32:
                case DbType.Int32:
                    return "INTEGER";
                case DbType.Int64:
                case DbType.UInt64:
                    return "BIGINT";
                case DbType.Single:
                    // A C# float grouped with SByte/Byte produced a SMALLINT (integer) column,
                    // truncating the value and dropping fractions. REAL is PostgreSQL's 4-byte
                    // single-precision float (same class of bug as MSSql CR-H087).
                    return "REAL";
                case DbType.SByte:
                case DbType.Byte:
                    return "SMALLINT";
                case DbType.Object:
                case DbType.Binary:
                    return "BYTEA";
                case DbType.Guid:
                    return "UUID";
                case DbType.String:
                case DbType.StringFixedLength:
                case DbType.AnsiString:
                case DbType.AnsiStringFixedLength:
                default:
                    if (field is { TextLength: int textLength }) // TASK-268: a CharField's length, a TimeOnly's 8
                    {
                        return string.Format("VARCHAR({0})", textLength);
                    }
                    else
                    {
                        return "TEXT";
                    }
            }
        }

        /// <summary>
        /// A <c>BOOLEAN</c> default must be <c>TRUE</c>/<c>FALSE</c>: <c>DEFAULT 0</c> is refused with
        /// "column is of type boolean but default expression is of type integer" (TASK-510, measured on 16).
        /// </summary>
        public override string DefaultValueLiteral(object value)
            => value is bool b ? (b ? "TRUE" : "FALSE") : base.DefaultValueLiteral(value);

        /// <inheritdoc />
        public override string FieldDefinition(AbstractField field)
        {
            var result = new StringBuilder();
            if (field != null)
            {
                result.Append(field.Name);

                // CR-M142: emit the SERIAL type directly rather than String.Replace-ing the composed
                // definition (brittle string surgery on the whole field text). Choose the auto-increment
                // pseudo-type at emit time.
                string sqlType;
                if (field.IsAutoincrement && (field.Type == DbType.Int64 || field.Type == DbType.UInt64))
                {
                    sqlType = "BIGSERIAL";
                }
                else if (field.IsAutoincrement && (field.Type == DbType.Int32 || field.Type == DbType.UInt32))
                {
                    sqlType = "SERIAL";
                }
                else if (field.IsAutoincrement && (field.Type == DbType.Int16 || field.Type == DbType.UInt16))
                {
                    sqlType = "SMALLSERIAL";
                }
                else
                {
                    sqlType = ConvertType(field.Type, field);
                }
                result.AppendFormat(" {0}", sqlType);

                // TASK-303 -- inline only when this is the ONLY primary field. With more than one,
                // AbstractConnector.CreateTable emits a table-level PRIMARY KEY (a, b) instead;
                // two inline clauses are rejected by every provider (PostgreSQL 42P16, SQLite
                // "more than one primary key").
                if (field.UsesInlinePrimaryConstraint && EmitsPrimaryKey(field))
                {
                    result.AppendFormat(" PRIMARY KEY");
                }
                // TASK-275 — see AbstractField.UsesInlineUniqueConstraint. Behaviour-preserving here.
                if (field.UsesInlineUniqueConstraint && !field.IsPrimary)
                {
                    result.AppendFormat(" UNIQUE");
                }
                if (field.IsNotNull)
                {
                    result.AppendFormat(" NOT NULL");
                }
            }
            return result.ToString();
        }

        /// <summary>
        /// Strips <see cref="DateTimeKind"/> from a <see cref="DateTime"/> before it is bound, so the value
        /// written is the wall clock the caller supplied and nothing else.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>What a Birko <c>DateTime</c> column means on PostgreSQL (TASK-256).</b> <see cref="ConvertType"/>
        /// maps <c>DbType.DateTime</c>/<c>DateTime2</c> to <c>TIMESTAMP</c> — <i>without</i> time zone — so the
        /// column stores wall-clock components and no offset. <c>Kind</c> is therefore not persisted, and every
        /// read returns <c>DateTimeKind.Unspecified</c>. Re-attaching the intended <c>Kind</c> is the caller's
        /// job; a consumer working in UTC gets its UTC wall clock back verbatim.
        /// </para>
        /// <para>
        /// <b>Why this has to exist.</b> The two write paths disagreed about a UTC-kinded value, and only one
        /// of them said so. <c>AddParameter</c> binds no <c>DbType</c>, so Npgsql infers from the value and
        /// picks <c>timestamptz</c> for <c>Kind=Utc</c>; the server then casts that into the timezone-less
        /// column <b>using the session's TimeZone</b>, silently storing 11:30 for a 10:30 UTC value on a
        /// UTC+1 server. The binary COPY writer passes <c>NpgsqlDbType.Timestamp</c> explicitly, and Npgsql
        /// refuses a <c>Kind=Utc</c> value outright. Loud on one path, silently shifted on the other, and the
        /// silent one is the dangerous half. Normalising here makes both paths store the same wall clock and
        /// makes the stored value independent of the server's TimeZone. It is deliberately narrow: for
        /// <c>Local</c> and <c>Unspecified</c> values this is already a no-op in effect, so only the
        /// <c>Kind=Utc</c> case changes.
        /// </para>
        /// <para>
        /// <b>Premise — every bound <c>DateTime</c> targets a <c>TIMESTAMP</c> column, so this is safe to apply
        /// unconditionally.</b> The parameterised path sees only a value and cannot know its target column, so
        /// that has to hold rather than be checked: an unmarked <c>DateTimeField</c> hardcodes
        /// <c>DbType.DateTime</c> and no attribute in <c>Attributes/Field.cs</c> can override a field's
        /// <c>DbType</c>.
        /// </para>
        /// <para>
        /// <b>TASK-263 falsified the original form of that premise, and the resolution is the bound value's CLR
        /// type rather than anything in this method.</b> As first written this said no field class produced
        /// <c>DbType.DateTimeOffset</c> at all, so <c>ConvertType</c>'s <c>TIMESTAMPTZ</c> arm was unreachable
        /// from a model. <c>[UtcField]</c> now reaches it: it maps a <c>DateTime</c> property to
        /// <c>DbType.DateTimeOffset</c>, and a bound <c>DateTime</c> arriving at such a column would be exactly
        /// the disaster the premise ruled out — stripped to <c>Unspecified</c>, inferred as <c>timestamp</c>,
        /// then re-read by the server in the session's time zone, an hour or more out with no error. It cannot
        /// happen, because <c>UtcDateTimeField.Write</c> returns a <b><c>DateTimeOffset</c></b>, which the
        /// <c>is DateTime</c> test below does not match. So this method needs no field context and no change;
        /// what it needs is for that <c>Write</c> to keep returning a <c>DateTimeOffset</c> — asserted directly
        /// by <c>UtcFieldMappingTests</c> and, through the stored instant on a non-UTC server, by
        /// <c>UtcFieldInstantLiveTests</c>.
        /// </para>
        /// <para>
        /// Not on <c>AbstractConnectorBase</c>, and TASK-263 measured why that was right rather than merely
        /// cautious: binding a <c>Kind=Utc</c> <c>DateTime</c> to each provider's plain <c>DateTime</c> column,
        /// under a non-UTC session where one exists, shifts the value on <b>PostgreSQL only</b> — MySQL 8.4,
        /// SQL Server 2022 and SQLite all store the wall clock unchanged. The asymmetry is this provider's, so
        /// the normalisation stays here.
        /// </para>
        /// <para>
        /// <b>Every parameterised binding site comes through here.</b> The bulk update and delete paths used to
        /// assign <c>.Value</c> to prepared placeholders, outside <c>AddParameter</c>; <c>Prepare()</c> kept a
        /// <c>Kind=Utc</c> value unshifted there, but nothing converted an enum, so an enum key threw (TASK-1007,
        /// measured). They now bind each row through <c>AddParameter</c> too, so this helper and the enum
        /// conversion reach them. <c>Bulk_update_does_not_shift_a_utc_value_on_a_non_utc_server</c> still pins the
        /// result. Only the binary <c>COPY</c> writer binds outside it, and it normalises explicitly.
        /// </para>
        /// </remarks>
        private static object? NormalizeTimestampValue(object? value)
        {
            if (value is DateTime dateTime && dateTime.Kind != DateTimeKind.Unspecified)
            {
                return DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);
            }
            return value;
        }

        /// <summary>
        /// TASK-1094: a [JsonField] value is bound as <c>jsonb</c>. Npgsql's documentation: a string written to a
        /// <c>jsonb</c> column must carry <see cref="NpgsqlDbType.Jsonb"/>, or it is sent as <c>text</c>, which the column
        /// refuses.
        /// </summary>
        protected override DbParameter CreateParameter(DbCommand command, string name, object? value)
        {
            if (value is not JsonText json) return base.CreateParameter(command, name, value);
            var parameter = (NpgsqlParameter)command.CreateParameter();
            parameter.ParameterName = name;
            parameter.NpgsqlDbType = NpgsqlDbType.Jsonb;
            parameter.Value = json.Value;
            return parameter;
        }

        /// <inheritdoc />
        protected override object? ConvertParameterValue(object? value)
        {
            // Enums persist as INTEGER (IntegerField) — bind the underlying integral value, never the
            // boxed enum, or the provider maps it to its own type and the comparison never matches.
            value = base.ConvertParameterValue(value);
            // TASK-256: and strip DateTimeKind, for a new and an overwritten parameter alike. No DbType is bound here, so Npgsql
            // infers from the value: a Kind=Utc DateTime infers timestamptz, which the server then casts into
            // the timezone-less TIMESTAMP column using the SESSION's TimeZone — storing a shifted instant with
            // no error on any non-UTC server. This is the silent twin of the COPY writer's loud refusal, and
            // both must be normalised or the two paths store different instants for one value (and a
            // bulk-written row stops matching a filter bound here).
            return NormalizeTimestampValue(value);
        }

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

        #region Native Bulk Operations

        private static NpgsqlDbType DbTypeToNpgsqlDbType(DbType dbType)
        {
            return dbType switch
            {
                DbType.Boolean => NpgsqlDbType.Boolean,
                DbType.Byte or DbType.SByte => NpgsqlDbType.Smallint,
                DbType.Single => NpgsqlDbType.Real,
                DbType.Int16 or DbType.UInt16 => NpgsqlDbType.Smallint,
                DbType.Int32 or DbType.UInt32 => NpgsqlDbType.Integer,
                DbType.Int64 or DbType.UInt64 => NpgsqlDbType.Bigint,
                DbType.Decimal or DbType.VarNumeric or DbType.Currency => NpgsqlDbType.Numeric,
                DbType.Double => NpgsqlDbType.Double,
                DbType.Guid => NpgsqlDbType.Uuid,
                DbType.Date => NpgsqlDbType.Date,
                DbType.Time => NpgsqlDbType.Time,
                DbType.DateTime or DbType.DateTime2 => NpgsqlDbType.Timestamp,
                DbType.DateTimeOffset => NpgsqlDbType.TimestampTz,
                DbType.Binary or DbType.Object => NpgsqlDbType.Bytea,
                _ => NpgsqlDbType.Text,
            };
        }

        public void BulkInsert(Type type, IEnumerable<object> models)
        {
            if (models == null || !models.Any())
                return;

            // TASK-901: refuses a rejected column name before any SQL, as every typed overload (TASK-872); never null (rule 53).
            var table = LoadUsableTable(type);
            RequireUtcWritable(table);   // TASK-1028
            // TASK-183, SH-L252: UseBinaryImport = false writes through the INSERT path, for a server or proxy that refuses COPY.
            // The flag was carried and documented, and COPY ran regardless.
            if (_settings is PostgreSqlSettings { UseBinaryImport: false })
            {
                Insert(table, models);
                return;
            }

            var fields = table.Fields.Select(f => f.Value).Where(f => !f.IsAutoincrement).ToList();
            if (!fields.Any())
                return;

            // Bare, not quoted — the sixth instance of the identifier family in § Conventions, and it means
            // this COPY has NEVER worked for a PascalCase-named column. CreateTable quotes the table name and
            // emits column definitions BARE, so on PostgreSQL every base column is stored case-folded
            // ("Name" -> name) while the table keeps its case. A quoted "Name" in the COPY column list
            // therefore cannot resolve: measured against 16, `COPY "T" ("Name") FROM STDIN` is
            // 42703 column "Name" of relation "T" does not exist. Found by this task's own regression test,
            // which could not otherwise reach the boundary behaviour it is here to prove.
            //
            // The reserved-word objection does not apply: a column needing quotes could not have had its
            // table created in the first place (CREATE TABLE "T" (Order text) is already a syntax error), so
            // there is no working case to break. MySQL's identical spelling is left alone deliberately —
            // column names there are case-insensitive, so nothing is broken and changing it is risk for
            // nothing.
            var columnList = string.Join(", ", fields.Select(f => f.Name));
            var copyCommand = "COPY " + TableIdentifier(table.Name)
                + " (" + columnList + ") FROM STDIN (FORMAT BINARY)";

            // A bulk write must JOIN an open boundary on this database rather than open a second connection.
            // On PostgreSQL two connections are perfectly legal, so before this the COPY committed
            // independently and SURVIVED the owner's rollback — no error anywhere, which is the dangerous
            // half of the defect (SQLite at least blocked and failed loudly). Npgsql supports a binary
            // import inside an already-open transaction, so participating needs nothing but the boundary's
            // connection, and the boundary's commit is what makes the rows durable.
            //
            // RunBulkOnConnection rather than RunBulk: COPY carries its own atomicity and ran unwrapped
            // here, so the owned path is left exactly as it was — a connection and no transaction.
            // retryWhenOwned: false for the same reason — this path never retried.
            RunBulkOnConnection(copyCommand, (dbConnection, _, owned) =>
            {
                var connection = (NpgsqlConnection)dbConnection;
                try
                {
                    // TASK-875: the COPY is the statement sent; its rows follow as binary data, so the text has no values.
                    AnnounceStatement(copyCommand);
                    using var writer = connection.BeginBinaryImport(copyCommand);
                    foreach (var model in models)
                    {
                        writer.StartRow();
                        foreach (var field in fields)
                        {
                            var value = field.Write(model);
                            if (value == null)
                            {
                                writer.WriteNull();
                            }
                            else
                            {
                                // TASK-256: strip Kind first. Npgsql refuses a Kind=Utc DateTime for the
                                // explicit NpgsqlDbType.Timestamp below, so before this every UTC-kinded
                                // entity threw here — which is every AbstractLogModel descendant.
                                if (value is JsonText json) writer.Write(json.Value, NpgsqlDbType.Jsonb); // TASK-1094
                                else writer.Write(NormalizeTimestampValue(value), DbTypeToNpgsqlDbType(field.Type));
                            }
                        }
                    }
                    writer.Complete();
                }
                catch (Exception ex)
                {
                    InitException(ex, copyCommand);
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
            RequireUtcWritable(table);   // TASK-1028
            // TASK-183, SH-L252: as the synchronous BulkInsert.
            if (_settings is PostgreSqlSettings { UseBinaryImport: false })
            {
                await InsertAsync(table, models, ct).ConfigureAwait(false);
                return;
            }

            var fields = table.Fields.Select(f => f.Value).Where(f => !f.IsAutoincrement).ToList();
            if (!fields.Any())
                return;

            // Bare, not quoted — see BulkInsert above: a quoted column cannot resolve against the
            // case-folded identifier the bare DDL created.
            var columnList = string.Join(", ", fields.Select(f => f.Name));
            var copyCommand = "COPY " + TableIdentifier(table.Name)
                + " (" + columnList + ") FROM STDIN (FORMAT BINARY)";

            // See BulkInsert above: the COPY joins an open boundary instead of opening a second connection,
            // which on PostgreSQL is what let a bulk insert survive the owner's rollback silently.
            await RunBulkOnConnectionAsync(copyCommand, async (dbConnection, _, owned) =>
            {
                var connection = (NpgsqlConnection)dbConnection;
                try
                {
                    AnnounceStatement(copyCommand);
                    await using var writer = await connection.BeginBinaryImportAsync(copyCommand, ct).ConfigureAwait(false);
                    foreach (var model in models)
                    {
                        ct.ThrowIfCancellationRequested();
                        await writer.StartRowAsync(ct).ConfigureAwait(false);
                        foreach (var field in fields)
                        {
                            var value = field.Write(model);
                            if (value == null)
                            {
                                await writer.WriteNullAsync(ct).ConfigureAwait(false);
                            }
                            else
                            {
                                // TASK-256: see the sync twin above.
                                if (value is JsonText json) await writer.WriteAsync(json.Value, NpgsqlDbType.Jsonb, ct).ConfigureAwait(false); // TASK-1094
                                else await writer.WriteAsync(NormalizeTimestampValue(value), DbTypeToNpgsqlDbType(field.Type), ct).ConfigureAwait(false);
                            }
                        }
                    }
                    await writer.CompleteAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    InitException(ex, copyCommand);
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
            RequireUtcWritable(table);   // TASK-1028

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
            // On PostgreSQL two connections are perfectly legal, so before this the statements committed on
            // their own transaction and SURVIVED the owner's rollback with no error anywhere — the quiet
            // half of the defect. retryWhenOwned: false keeps the own-connection path exactly as it shipped;
            // this path never retried and the fix is not the place to start.
            var unmatched = new List<object>();
            RunBulk("BulkUpdate " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (NpgsqlConnection)dbConnection;
                var transaction = (NpgsqlTransaction)dbTransaction;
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

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter), as
                    // every other write binds them. The placeholders this replaced held DBNull, were prepared, and had .Value assigned per
                    // row, which skipped the conversion: an enum key reached Npgsql as a CLR enum and the statement threw (measured). Not
                    // prepared any more: with a parameter replaced after Prepare(), Npgsql matched no row at all (measured). A Kind=Utc
                    // DateTime, which Prepare() used to keep unshifted, is now normalised by ConvertParameterValue (TASK-256).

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
            RequireUtcWritable(table);   // TASK-1028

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

            // Joins an open boundary instead of opening a second connection — see BulkUpdate above.
            var unmatched = new List<object>();
            await RunBulkAsync("BulkUpdateAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (NpgsqlConnection)dbConnection;
                var transaction = (NpgsqlTransaction)dbTransaction;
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

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter), as
                    // every other write binds them. The placeholders this replaced held DBNull, were prepared, and had .Value assigned per
                    // row, which skipped the conversion: an enum key reached Npgsql as a CLR enum and the statement threw (measured). Not
                    // prepared any more: with a parameter replaced after Prepare(), Npgsql matched no row at all (measured). A Kind=Utc
                    // DateTime, which Prepare() used to keep unshifted, is now normalised by ConvertParameterValue (TASK-256).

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

            // Joins an open boundary instead of opening a second connection — see BulkUpdate above.
            RunBulk("BulkDelete " + table.Name, (dbConnection, dbTransaction, owned) =>
            {
                var connection = (NpgsqlConnection)dbConnection;
                var transaction = (NpgsqlTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "DELETE FROM " + TableIdentifier(table.Name)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter), as
                    // every other write binds them. The placeholders this replaced held DBNull, were prepared, and had .Value assigned per
                    // row, which skipped the conversion: an enum key reached Npgsql as a CLR enum and the statement threw (measured). Not
                    // prepared any more: with a parameter replaced after Prepare(), Npgsql matched no row at all (measured). A Kind=Utc
                    // DateTime, which Prepare() used to keep unshifted, is now normalised by ConvertParameterValue (TASK-256).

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

            // Joins an open boundary instead of opening a second connection — see BulkUpdate above.
            await RunBulkAsync("BulkDeleteAsync " + table.Name, async (dbConnection, dbTransaction, owned) =>
            {
                var connection = (NpgsqlConnection)dbConnection;
                var transaction = (NpgsqlTransaction)dbTransaction;
                string? commandText = null;
                try
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;

                    var whereClauses = primaryFields.Select(f => f.Name + " = @PK_" + f.Name.Replace(".", ""));
                    command.CommandText = "DELETE FROM " + TableIdentifier(table.Name)
                        + " WHERE " + string.Join(" AND ", whereClauses);
                    commandText = command.CommandText;

                    // TASK-1007 (rule 28): each row's values are bound through AddParameter (ConvertParameterValue + CreateParameter), as
                    // every other write binds them. The placeholders this replaced held DBNull, were prepared, and had .Value assigned per
                    // row, which skipped the conversion: an enum key reached Npgsql as a CLR enum and the statement threw (measured). Not
                    // prepared any more: with a parameter replaced after Prepare(), Npgsql matched no row at all (measured). A Kind=Utc
                    // DateTime, which Prepare() used to keep unshifted, is now normalised by ConvertParameterValue (TASK-256).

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
