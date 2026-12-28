using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Birko.Data.SQL.SchemaDrift;

namespace Birko.Data.SQL.Connectors
{
    /// <summary>
    /// Reports a column whose stored type no longer matches what the model declares (TASK-269).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why this needs a dialect branch, when the neighbouring diagnostic deliberately avoided one.</b>
    /// Consumer Symbio's <c>SchemaDriftCheck</c> reads <c>SELECT * FROM T WHERE 1 = 0</c> and takes the
    /// reader's column <i>names</i>, on the stated grounds that a per-provider catalogue query would mean
    /// "a diagnostic that only runs on the dialect the developer happens to use". That reasoning is right
    /// for names and does not survive the type half: measured on Microsoft.Data.Sqlite,
    /// <c>GetDataTypeName()</c> returns <c>VARCHAR</c> for a <c>VARCHAR(255)</c> column and
    /// <c>DECIMAL</c> for a <c>DECIMAL(18,2)</c> one, and <c>GetColumnSchema()</c> answers
    /// <c>ColumnSize = -1</c> with null precision and scale. So the width is <b>not obtainable</b> from
    /// the provider-independent surface, and a check built on it would report TASK-264's money case —
    /// <c>DECIMAL(18,0)</c> against <c>DECIMAL(18,2)</c>, the same keyword — as perfectly healthy.
    /// </para>
    /// <para>
    /// The framework's answer to "don't let a dialect branch rot" is not to avoid the branch but to state
    /// it once per provider on the connector and assert every side of it, exactly as
    /// <see cref="AbstractConnectorBase.SupportsTransactionalDdl"/>,
    /// <see cref="AbstractConnectorBase.FoldsUnquotedIdentifiers"/>, <c>SupportsPartialIndexes</c> and
    /// <c>RequiresOrderByForPaging</c> already are. Symbio had no connector to hang one on; this does.
    /// </para>
    /// <para>
    /// ⚠ <b>Never use <c>DbDataReader.GetFieldType()</c> for this.</b> Measured on the same probe: it
    /// reports the stored <i>value's</i> affinity rather than the declaration, so a SQLite <c>REAL</c>
    /// column holding the text <c>'not-a-number'</c> reads back as <c>String</c>, and one column answered
    /// <c>String</c> empty and <c>Double</c> populated. A drift check built on it would report drift, or
    /// not, according to which rows happen to be in the table. <c>GetDataTypeName()</c> is stable across
    /// all three cases — it is only insufficient, not unstable.
    /// </para>
    /// </remarks>
    public abstract partial class AbstractConnector
    {
        /// <summary>
        /// A column as the database actually holds it, before rendering.
        /// </summary>
        protected sealed class StoredColumn
        {
            public StoredColumn(string name, string typeName, long? size = null, int? precision = null, int? scale = null)
            {
                Name = name;
                TypeName = typeName;
                Size = size;
                Precision = precision;
                Scale = scale;
            }

            public string Name { get; }

            /// <summary>The bare type keyword as the catalogue reports it, e.g. <c>nvarchar</c>.</summary>
            public string TypeName { get; }

            /// <summary>Character/byte width where the catalogue separates it, else null.</summary>
            public long? Size { get; }

            public int? Precision { get; }

            public int? Scale { get; }

            /// <summary>
            /// Whether the column allows NULL, read from the catalogue column aliased <see cref="StoredNullableColumn"/>;
            /// null when a provider's query does not supply it, in which case nullability is not compared (TASK-620).
            /// </summary>
            public bool? IsNullable { get; set; }

            /// <summary>
            /// Whether the column is part of the table's primary key, read from the column aliased
            /// <see cref="StoredPrimaryColumn"/>; null when a provider's query does not supply it (TASK-567).
            /// </summary>
            public bool? IsPrimary { get; set; }
        }

        /// <summary>The alias a <see cref="StoredColumnsSql"/> query gives its "this column is a key column" value.</summary>
        protected const string StoredPrimaryColumn = "birko_primary";

        /// <summary>
        /// The alias a <see cref="StoredColumnsSql"/> query gives its "this column allows NULL" value, normalised to a
        /// boolean or 0/1. Read by name, so a provider adds one column to its query and no reader code.
        /// </summary>
        protected const string StoredNullableColumn = "birko_nullable";


        /// <summary>
        /// The statement that lists <paramref name="tableName"/>'s columns, or null on a provider whose
        /// catalogue this framework does not know how to read.
        /// </summary>
        /// <remarks>
        /// Returning null is a first-class answer, not a failure: it produces an <b>unsupported</b>
        /// report rather than an empty one, so a provider nobody has taught cannot masquerade as a clean
        /// bill of health. The name is interpolated, so it is escaped as a literal by the override —
        /// every current override passes it through <see cref="SqlLiteral.EscapeLiteral"/>
        /// or a parameter.
        /// </remarks>
        protected virtual string? StoredColumnsSql(string tableName) => null;

        /// <summary>
        /// Reads one row of <see cref="StoredColumnsSql"/>'s result. Overridden together with it.
        /// </summary>
        protected virtual StoredColumn ReadStoredColumn(DbDataReader reader) =>
            new StoredColumn(reader.GetString(0), reader.IsDBNull(1) ? string.Empty : reader.GetString(1));

        /// <summary>
        /// Renders a stored column into the vocabulary <see cref="AbstractConnectorBase.ConvertType"/>
        /// emits, so the comparison itself stays provider-independent.
        /// </summary>
        protected virtual string RenderStoredType(StoredColumn column) => column.TypeName;

        /// <summary>
        /// Compares what <paramref name="type"/> declares against the table behind it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The declared side is <see cref="AbstractConnectorBase.ConvertType"/> — the same producer
        /// <c>CREATE TABLE</c> uses — so this cannot drift away from the DDL, and a future column-typing
        /// rule is covered without being restated here (§ Conventions' one-producer rule, applied to a
        /// comparison rather than to a name).
        /// </para>
        /// <para>
        /// ⚠ <b>On demand only.</b> This is never called from schema-ensure: it costs a catalogue
        /// round-trip on first use of every store, and a diagnostic that can stop a store starting is the
        /// defect TASK-204 and TASK-254 removed.
        /// </para>
        /// </remarks>
        public SchemaDriftReport DetectDrift(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            // DataBase.LoadTable returns null for a type carrying no [Table] attribute and no
            // ModelMap registration. A DIAGNOSTIC must not answer that with a NullReferenceException --
            // it is the most likely thing a host passes by mistake (a DTO, a view model), and § TASK-290
            // records this same shape reaching a consumer as an NRE out of schema-ensure. Report it.
            var table = DataBase.TryLoadTable(type);
            if (table == null || string.IsNullOrEmpty(table.Name))
            {
                return new SchemaDriftReport(type.Name, supported: false, tableExists: false,
                    Array.Empty<ColumnDrift>(),
                    $"{type.FullName} is not a mapped entity: it has no [Table] attribute and no ModelMap registration.");
            }

            var sql = StoredColumnsSql(table.Name);
            if (string.IsNullOrEmpty(sql))
            {
                return new SchemaDriftReport(table.Name, supported: false, tableExists: false,
                    Array.Empty<ColumnDrift>(),
                    $"{GetType().Name} does not expose a column catalogue this framework can read.");
            }

            var stored = ReadStoredColumns(sql!);
            if (stored.Count == 0)
            {
                // Not drift. A store creates its table on first use, so an entity nobody has touched
                // legitimately has no table -- and TASK-211's reader answers a missing table with an
                // empty result rather than throwing, so "absent" and "empty" arrive here identically.
                return new SchemaDriftReport(table.Name, supported: true, tableExists: false,
                    Array.Empty<ColumnDrift>(),
                    $"Table \"{table.Name}\" does not exist yet, or has no columns.");
            }

            var drifts = new List<ColumnDrift>();
            var seen = new HashSet<string>(StoredColumnNameComparer);
            var keyFields = new HashSet<Fields.AbstractField>(DataBase.GetPrimaryFields(type));

            foreach (var field in table.Fields.Values)
            {
                var storedName = StoredColumnName(field.Name);
                seen.Add(storedName);

                var declared = ConvertType(field.Type, field);
                if (!stored.TryGetValue(storedName, out var actual))
                {
                    // TASK-610. Present under another case only, on a provider where that is another
                    // identifier: no query reaches it, and adding the reachable one would orphan its values.
                    var other = stored.Values.FirstOrDefault(c => string.Equals(c.Name, storedName, StringComparison.OrdinalIgnoreCase));
                    if (other != null)
                    {
                        seen.Add(other.Name);
                        drifts.Add(new ColumnDrift(table.Name, field.Name, ColumnDriftKind.CaseMismatch, declared, RenderStoredType(other), other.Name));
                        continue;
                    }

                    drifts.Add(new ColumnDrift(table.Name, field.Name, ColumnDriftKind.Missing, declared, null));
                    continue;
                }

                var rendered = RenderStoredType(actual);
                if (!SameColumnType(declared, rendered))
                {
                    drifts.Add(new ColumnDrift(table.Name, field.Name, ColumnDriftKind.TypeMismatch, declared, rendered));
                }

                // TASK-620: nullability, compared only where the catalogue said. The declared side is IsNotNull, the
                // flag every FieldDefinition emits NOT NULL from (rule 63). Key columns are skipped, the key being
                // what DataBase.GetPrimaryFields says (an AbstractModel's Guid when nothing is declared): the framework
                // always writes a key, providers disagree on what a key implies (PostgreSQL, SQL Server and MySQL make
                // it NOT NULL; SQLite does not), and whether the key is declared at all is TASK-567's question.
                // TASK-567: the key, declared against stored. A table created before a key-less model's Guid became its
                // key has no key at all, and accepts a second row with the same Guid.
                var declaredPrimary = EmitsPrimaryKey(field);
                if (actual.IsPrimary is bool storedPrimary && storedPrimary != declaredPrimary)
                {
                    drifts.Add(new ColumnDrift(table.Name, field.Name, ColumnDriftKind.KeyMismatch,
                        declared + (declaredPrimary ? " PRIMARY KEY" : " (not a key)"),
                        rendered + (storedPrimary ? " PRIMARY KEY" : " (not a key)")));
                }

                var declaredNotNull = field.IsNotNull;
                if (!keyFields.Contains(field) && actual.IsNullable is bool storedNullable && storedNullable == declaredNotNull)
                {
                    drifts.Add(new ColumnDrift(table.Name, field.Name, ColumnDriftKind.NullabilityMismatch,
                        declared + (declaredNotNull ? " NOT NULL" : " NULL"),
                        rendered + (storedNullable ? " NULL" : " NOT NULL")));
                }
            }

            foreach (var kvp in stored)
            {
                if (!seen.Contains(kvp.Key))
                {
                    drifts.Add(new ColumnDrift(table.Name, kvp.Key, ColumnDriftKind.Unexpected, null, RenderStoredType(kvp.Value)));
                }
            }

            return new SchemaDriftReport(table.Name, supported: true, tableExists: true, drifts, null, DetectIndexDrift(table));
        }

        /// <summary>
        /// A statement returning one integer, non-zero when this database resolves identifiers case-sensitively. It is
        /// for a provider where that is the database's configuration rather than the dialect's; null means "the dialect
        /// decides" (<see cref="AbstractConnectorBase.FoldsUnquotedIdentifiers"/>).
        /// </summary>
        /// <remarks>
        /// TASK-611. SQL Server resolves a column reference by the database collation: under <c>Latin1_General_CS_AS</c>
        /// the bare <c>SupplierVatin</c> this framework emits does not reach <c>suppliervatin</c> (measured:
        /// "Invalid column name"), so a case-insensitive drift match reported clean a table no query could read.
        /// </remarks>
        protected virtual string? IdentifierCaseSensitivitySql => null;

        private StringComparer? _storedColumnNameComparer;

        /// <inheritdoc />
        /// <remarks>
        /// Asked of the database once per connector and remembered: a collation is the database's state, not a
        /// caller's, so the process-wide connector is the right place to keep it (unlike rule 36's per-caller state).
        /// </remarks>
        public override StringComparer StoredColumnNameComparer
            => _storedColumnNameComparer ??= ResolveStoredColumnNameComparer();

        private StringComparer ResolveStoredColumnNameComparer()
        {
            var sql = IdentifierCaseSensitivitySql;
            if (string.IsNullOrEmpty(sql))
            {
                return base.StoredColumnNameComparer;
            }

            var caseSensitive = false;
            foreach (var row in RunReaderCommand(
                command => { command.CommandText = sql; },
                reader => new List<object> { Convert.ToInt32(reader.GetValue(0)) != 0 }))
            {
                foreach (var item in row)
                {
                    caseSensitive = item is true;
                }
            }
            return caseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        }

        /// <summary>
        /// This provider's index manager, the one reader of stored indexes (TASK-622). Null where the provider has none,
        /// and then index drift is not reported.
        /// </summary>
        protected virtual IndexManagement.SqlIndexManager? CreateIndexManager() => null;

        /// <summary>
        /// Compares every index the model declares with the table's (TASK-622): by name, then ordered columns (declared
        /// names folded the way they are stored), then uniqueness. Undeclared stored indexes are not drift: a DBA's own
        /// index is legitimate. Partial-index predicates are not compared.
        /// </summary>
        private IReadOnlyList<IndexDrift> DetectIndexDrift(Tables.Table table)
        {
            if (table.Indexes == null || table.Indexes.Count == 0) return Array.Empty<IndexDrift>();
            var manager = CreateIndexManager();
            if (manager == null) return Array.Empty<IndexDrift>();

            var stored = manager.ListAsync(table.Name).GetAwaiter().GetResult();
            var byName = new Dictionary<string, Patterns.IndexManagement.IndexInfo>(StoredColumnNameComparer);
            foreach (var index in stored)
            {
                byName.TryAdd(index.Name, index);
            }

            var drifts = new List<IndexDrift>();
            foreach (var declared in table.Indexes.Values)
            {
                var declaredShape = (declared.Unique ? "UNIQUE " : string.Empty)
                    + "(" + string.Join(", ", declared.Columns.Select(c => c.ColumnName)) + ")";
                if (!byName.TryGetValue(declared.Name, out var actual))
                {
                    drifts.Add(new IndexDrift(table.Name, declared.Name, IndexDriftKind.Missing, declaredShape, null));
                    continue;
                }

                var storedShape = (actual.Unique ? "UNIQUE " : string.Empty)
                    + "(" + string.Join(", ", actual.Fields.Select(f => f.Name)) + ")";
                var sameColumns = declared.Columns.Select(c => StoredColumnName(c.ColumnName))
                    .SequenceEqual(actual.Fields.Select(f => f.Name), StoredColumnNameComparer);
                if (!sameColumns)
                {
                    drifts.Add(new IndexDrift(table.Name, declared.Name, IndexDriftKind.ColumnsDiffer, declaredShape, storedShape));
                }
                else if (actual.Unique != declared.Unique)
                {
                    drifts.Add(new IndexDrift(table.Name, declared.Name, IndexDriftKind.UniquenessDiffers, declaredShape, storedShape));
                }
            }
            return drifts;
        }

        /// <summary>TASK-1028: the table mappings whose <c>[UtcField]</c> columns were checked writable; only a pass is remembered.</summary>
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Tables.Table, object> _utcWritableTables = new();

        /// <summary>
        /// TASK-1028 (the user's decision, 2026-12-28): refuses a write through <paramref name="table"/> (the mapping that writes)
        /// when this provider says one of its <c>[UtcField]</c> columns would store a shifted instant (<see cref="UtcWriteRefusal"/>).
        /// Checked once per mapping and connector; only a pass is remembered, so applying the repair the refusal names takes effect
        /// without a restart. Reads are not checked: they are correct. A second mapping of the same table without the
        /// <c>[UtcField]</c> (a wall-clock model) writes wall clocks and passes.
        /// </summary>
        /// <exception cref="InvalidOperationException">A <c>[UtcField]</c> column would store a shifted instant.</exception>
        protected internal void RequireUtcWritable(Tables.Table? table)
        {
            if (table == null || _utcWritableTables.TryGetValue(table, out _)) return;
            var utcFields = table.Fields.Values.OfType<Fields.UtcDateTimeField>().ToList();
            if (utcFields.Count > 0 && UtcWriteRefusal(table, utcFields) is string refusal)
                throw new InvalidOperationException(refusal);
            _utcWritableTables.AddOrUpdate(table, true);
        }

        /// <summary>
        /// TASK-1028: the guard for a write funnel that knows only the table's name: the one loaded mapping of that name, when
        /// there is exactly one (the usual case). With several mappings the entry point that knows which one writes checks it.
        /// </summary>
        protected internal void RequireUtcWritable(string? tableName)
        {
            if (string.IsNullOrEmpty(tableName)) return;
            var tables = DataBase.LoadedTablesNamed(tableName!).Take(2).ToList();
            if (tables.Count == 1) RequireUtcWritable(tables[0]);
        }

        /// <summary>
        /// TASK-1028: why a write of these <c>[UtcField]</c> columns of <paramref name="table"/> would store a shifted instant, or
        /// null. Base: never (the provider stores the instant it is given). PostgreSQL answers for a column still
        /// <c>timestamp</c> on a session whose time zone is not UTC.
        /// </summary>
        protected virtual string? UtcWriteRefusal(Tables.Table table, IReadOnlyList<Fields.UtcDateTimeField> utcFields) => null;

        /// <summary>TASK-1028: the stored type of each column of <paramref name="tableName"/> (empty when it does not exist yet), in
        /// <see cref="ConvertType"/>'s spelling; the drift check's catalogue read (rule 63).</summary>
        protected Dictionary<string, string> StoredColumnTypes(string tableName)
        {
            var sql = StoredColumnsSql(tableName);
            if (string.IsNullOrEmpty(sql)) return new Dictionary<string, string>(StoredColumnNameComparer);
            return ReadStoredColumns(sql!).ToDictionary(c => c.Key, c => RenderStoredType(c.Value), StoredColumnNameComparer);
        }

        /// <summary>TASK-1028: the first column of the first row <paramref name="sql"/> answers, on a connection of this connector.</summary>
        protected object? ReadScalar(string sql)
        {
            foreach (var row in RunReaderCommand(command => { command.CommandText = sql; }, reader => new List<object> { reader.IsDBNull(0) ? DBNull.Value : reader.GetValue(0) }))
                foreach (var value in row)
                    return value is DBNull ? null : value;
            return null;
        }

        private Dictionary<string, StoredColumn> ReadStoredColumns(string sql)
        {
            var result = new Dictionary<string, StoredColumn>(StoredColumnNameComparer);

            // ⚠ The transform is invoked ONCE PER ROW with the reader already positioned --
            // RunReaderCommandOn drives reader.Read() itself. A transform that loops internally skips
            // the current row and consumes the rest, so exactly the FIRST column goes missing and every
            // table reports a spurious Missing drift. Measured: it cost the first column of every table
            // until the tests caught it.
            foreach (var row in RunReaderCommand(
                command => { command.CommandText = sql; },
                reader =>
                {
                    var column = ReadStoredColumn(reader);
                    column.IsNullable = ReadStoredFlag(reader, StoredNullableColumn);
                    column.IsPrimary = ReadStoredFlag(reader, StoredPrimaryColumn);
                    return new List<object> { column };
                }))
            {
                foreach (var item in row)
                {
                    if (item is StoredColumn column && !string.IsNullOrEmpty(column.Name))
                    {
                        result[column.Name] = column;
                    }
                }
            }

            return result;
        }

        private static bool? ReadStoredFlag(DbDataReader reader, string alias)
        {
            for (var i = 0; i < reader.FieldCount; i++)
            {
                if (string.Equals(reader.GetName(i), alias, StringComparison.OrdinalIgnoreCase))
                {
                    return reader.IsDBNull(i) ? null : Convert.ToBoolean(reader.GetValue(i));
                }
            }
            return null;
        }

        /// <summary>
        /// Whether two rendered column types mean the same thing.
        /// </summary>
        /// <remarks>
        /// Case- and space-insensitive, because a catalogue reports its own casing (<c>nvarchar</c>)
        /// while <c>ConvertType</c> emits the framework's (<c>NVARCHAR</c>), and neither is more correct.
        /// Nothing else is normalised away: a difference in width or scale is exactly what this exists to
        /// find, so <c>DECIMAL(18,0)</c> and <c>DECIMAL(18,2)</c> must not compare equal.
        /// </remarks>
        internal static bool SameColumnType(string? declared, string? stored)
        {
            static string Normalize(string? value) =>
                new string((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();

            return Normalize(declared) == Normalize(stored);
        }
    }
}
