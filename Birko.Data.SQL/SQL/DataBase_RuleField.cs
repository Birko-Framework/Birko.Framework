using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Birko.Data.SQL
{
    public static partial class DataBase
    {
        /// <summary>
        /// A plain SQL column identifier, optionally qualified by one table name: <c>Rank</c>,
        /// <c>label_col</c>, <c>PRows.Rank</c>. Nothing else — no whitespace, no operators, no quotes, no
        /// parentheses, no statement separator, no comment marker.
        /// <para>
        /// Anchored with <c>\z</c>, not <c>$</c>: in .NET <c>$</c> also matches immediately before a
        /// trailing newline, so <c>"Rank\n"</c> would satisfy a <c>$</c>-anchored pattern. That particular
        /// string is harmless (a trailing newline is SQL whitespace) and a payload after the newline is
        /// still refused, but an anchor that admits a character the pattern never listed is the wrong
        /// anchor for a guard whose entire job is "these characters and no others".
        /// </para>
        /// </summary>
        private static readonly Regex _bareIdentifier = new(
            @"\A[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)?\z",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// <see cref="_bareIdentifier"/> without the optional <c>Table.</c> qualifier — for a sink where a
        /// qualifier is not merely unnecessary but invalid (an index column list). Same <c>\A…\z</c>
        /// anchoring, for the same reason: .NET's <c>$</c> also matches before a trailing newline.
        /// </summary>
        private static readonly Regex _unqualifiedIdentifier = new(
            @"\A[A-Za-z_][A-Za-z0-9_]*\z",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Resolves a <see cref="Birko.Rules.Rule.Field"/> into the SQL select name of the column that
        /// <paramref name="entityType"/> actually has.
        /// <para>
        /// SH-H023 (TASK-111). Every condition strategy interpolates <c>Condition.Name</c> straight into
        /// <c>CommandText</c> — <c>EqualConditionStrategy</c> is literally
        /// <c>$"{condition.Name}{op}{value}"</c> — and <c>RuleConditionConverter</c> used to hand it
        /// <c>rule.Field</c> verbatim. A rule tree is configuration data and <c>docs/rules.md</c> advertises
        /// this path as producing "a direct WHERE clause", so caller text reached the statement. Measured
        /// against a real SQLite file, on a 3-row table, with a rule whose value matched nothing:
        /// <list type="bullet">
        /// <item><c>Field = "Rank OR 1=1 --"</c> returned <b>3 rows of 3</b>, silently.</item>
        /// <item><c>Field = "Rank; CREATE TABLE Pwned (x INTEGER); --"</c> <b>created the table</b>.</item>
        /// <item><c>Field = "(SELECT count(*) FROM sqlite_master)"</c> evaluated the subquery as the
        /// left operand — a blind-boolean oracle.</item>
        /// </list>
        /// The trailing <c> = @param</c> the strategy appends is not a mitigation: <c>--</c> comments it
        /// out. The parameter <i>name</i> is sanitised (<c>SqlBuilderContext.GenerateParameterName</c>),
        /// which is what made this look safe on a skim — the sanitisation was on the wrong string.
        /// </para>
        /// <para>
        /// A field that survives this method is a name read out of table metadata, never caller text:
        /// <b>the resolution IS the whitelist</b>. The same lookup fixes the ordinary-consumer half — a
        /// <c>[NamedField("label_col")]</c> property was emitted under its CLR name and the database
        /// answered <i>no such column: Label</i>, so a remapped property could not be filtered at all.
        /// </para>
        /// <para>
        /// Deliberately does NOT quote the resolved **column** identifier, for the reason
        /// <see cref="ResolveOrderFields"/> records for the ORDER BY sink: this codebase emits column
        /// identifiers bare everywhere and quotes only table names, so quoting here would break a working
        /// filter on PostgreSQL, where an unquoted DDL identifier is folded to lower case.
        /// </para>
        /// <para>
        /// It resolves **table-qualified**, matching what the expression path already emits for WHERE
        /// (<c>ResolveColumnName(exprType, name, withTableName: true)</c>) and closing the finding's
        /// "nothing qualifies the name, making it ambiguous in a join".
        /// The emitted <c>Table.Column</c> qualifier resolves against the statement's bare <c>FROM</c> alias, which
        /// TASK-211 gives every table (§ Conventions: a qualifier resolves against a bare alias), so a mixed-case table
        /// name no longer folds into PostgreSQL's <c>42P01 missing FROM-clause entry</c> (TASK-1020: this still described
        /// that failure as open).
        /// </para>
        /// </summary>
        /// <param name="entityType">The entity the rule filters; supplies the field metadata.</param>
        /// <param name="field">The rule's field — a CLR property name, or the mapped column name.</param>
        /// <returns>The resolved, table-qualified select name.</returns>
        /// <exception cref="ArgumentException">
        /// The field is blank, or matches no property and no column of <paramref name="entityType"/>.
        /// Filtering on something the entity does not have is a configuration error, and failing here names
        /// the field and the type instead of letting the database answer with a column name it never heard
        /// of — or, far worse, answering with rows.
        /// </exception>
        public static string ResolveRuleField(Type entityType, string? field)
        {
            if (entityType == null)
            {
                throw new ArgumentNullException(nameof(entityType));
            }
            if (string.IsNullOrWhiteSpace(field))
            {
                throw new ArgumentException(
                    $"A rule filtering {entityType.Name} has a blank Field. Every rule must name a mapped "
                    + "property or its column.",
                    nameof(field));
            }

            var table = TryLoadTable(entityType);
            var resolved = table == null ? null : ResolveFieldNameIn(new[] { table }, field!, withTableName: true);
            resolved ??= ResolveFieldSelectName?.Invoke(entityType, field!, true);

            if (string.IsNullOrEmpty(resolved))
            {
                throw new ArgumentException(
                    $"Rule field '{field}' does not resolve to a column of {entityType.Name}. "
                    + "Filter on a mapped property name or its column name.",
                    nameof(field));
            }

            return resolved!;
        }

        /// <summary>
        /// Guards a rule field on the type-less conversion path, where there is no entity to resolve
        /// against and the field is therefore emitted as given.
        /// <para>
        /// SH-H023 (TASK-111). This is strictly weaker than <see cref="ResolveRuleField"/> — it cannot fix
        /// a <c>[NamedField]</c>-remapped property, because it has no metadata to remap through. What it
        /// does guarantee is that whatever reaches <c>CommandText</c> is a single bare identifier, so none
        /// of the measured payloads survive: all four carry a space, an operator, a parenthesis or a
        /// statement separator. A bare identifier that names no column is at worst a database error, which
        /// is a wrong answer that reports itself; the payloads were wrong answers that did not.
        /// </para>
        /// <para>
        /// The type-less overloads are kept working rather than removed because a caller whose rule fields
        /// are already correct column names is doing nothing wrong, and every such rule keeps its exact
        /// pre-fix behaviour. Callers who want the remapping — and the stronger check — pass the entity
        /// type.
        /// </para>
        /// </summary>
        /// <exception cref="ArgumentException">The field is not a bare, optionally table-qualified identifier.</exception>
        public static string ValidateRuleFieldIdentifier(string? field)
        {
            if (string.IsNullOrWhiteSpace(field))
            {
                throw new ArgumentException(
                    "A rule has a blank Field. Every rule must name a column.", nameof(field));
            }

            if (!_bareIdentifier.IsMatch(field!))
            {
                throw new ArgumentException(
                    $"Rule field '{field}' is not a plain column identifier, and rule fields are "
                    + "interpolated into the WHERE clause. Pass the entity type to RuleConditionConverter "
                    + "so the field can be resolved against table metadata, or supply a bare column name.",
                    nameof(field));
            }

            return field!;
        }

        /// <summary>
        /// The same bare-identifier check applied to an <b>index</b> column name (TASK-245).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Third sink in the interpolated-identifier family, and it arrived as a consequence of a fix:
        /// TASK-245 made index column identifiers be emitted <b>bare</b>, because a quoted one cannot resolve
        /// the case-folded column that bare-column <c>CREATE TABLE</c> actually creates on PostgreSQL. That
        /// is safe wherever the name comes from table metadata — schema-ensure resolves
        /// <c>[IndexedField]</c> / <c>[CompositeIndex]</c> columns against mapped properties — but
        /// <c>IIndexManager.CreateAsync</c> takes its field names from the <b>caller</b> as free text and
        /// they land in <c>CommandText</c>. Before that change <c>QuoteIdentifier</c> was incidentally
        /// containing them; bare, the payload breaks out, exactly as SH-H023's rule field did.
        /// </para>
        /// <para>
        /// <c>SqlIndexManager</c> holds a table name and no entity type, so metadata resolution is
        /// unavailable and this is the sanctioned weaker fallback — it cannot fix a <c>[NamedField]</c>
        /// remapping, but it refuses every payload. It shares <c>_bareIdentifier</c> with
        /// <see cref="ValidateRuleFieldIdentifier"/> deliberately: one regex, so the two sinks cannot drift
        /// apart about what an acceptable identifier is, and anchored <c>\A…\z</c> because .NET's <c>$</c>
        /// also matches before a trailing newline.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentException">The name is blank or not a bare identifier.</exception>
        public static string ValidateIndexFieldIdentifier(string? field)
        {
            if (string.IsNullOrWhiteSpace(field))
            {
                throw new ArgumentException(
                    "An index field has a blank Name. Every indexed field must name a column.", nameof(field));
            }

            // NOT _bareIdentifier: that pattern allows an optional `Table.` qualifier, which is correct for
            // the WHERE-clause sink it was written for and WRONG here. A CREATE INDEX column list takes no
            // qualifier on any supported provider — `(Docs.Status)` is a syntax error, not a resolvable
            // column — and the framework-wide invariant is that a qualifier is only ever emitted where a bare
            // alias introduces it (TASK-211), which index DDL has none of. Accepting one would turn a clear
            // ArgumentException into a provider syntax error, i.e. the guard would pass the payload's
            // harmless cousin through to break the statement anyway.
            if (!_unqualifiedIdentifier.IsMatch(field!))
            {
                throw new ArgumentException(
                    $"Index field '{field}' is not a plain, unqualified column identifier, and index columns "
                    + "are interpolated bare into the CREATE INDEX statement. Supply a bare column name "
                    + "(a 'Table.Column' qualifier is not valid in an index column list).",
                    nameof(field));
            }

            return field!;
        }

        /// <summary>
        /// The same bare-identifier check applied to a <b>column reference</b> that is interpolated into a
        /// statement the caller does not otherwise control (TASK-255).
        /// </summary>
        /// <remarks>
        /// <para>
        /// Fourth sink in the interpolated-identifier family, and it arrived the same way the third did:
        /// a column reference must be emitted <b>bare</b> to resolve the case-folded column that
        /// bare-column <c>CREATE TABLE</c> actually creates on PostgreSQL, and bare removes the accidental
        /// containment that identifier quoting was providing. The first caller is
        /// <c>TimescaleDBMigration.BuildContinuousAggregateSql</c>, whose bucketing column reaches
        /// <c>time_bucket(…, &lt;col&gt;)</c> inside a <c>CREATE MATERIALIZED VIEW</c> body — a real
        /// identifier position, so neither literal escaping nor <c>CatalogueNameLiteral</c> applies.
        /// </para>
        /// <para>
        /// <b>Why this exists rather than a call to <see cref="ValidateIndexFieldIdentifier"/>.</b> The
        /// check is identical and deliberately shares <c>_unqualifiedIdentifier</c> with it, so the sinks
        /// cannot drift about what an acceptable identifier is. What differs is the <i>message</i>: that
        /// one names <c>CREATE INDEX</c> and an index column list, which would tell a migration author
        /// about indexes they never mentioned. A refusal has to name the door the caller actually has
        /// (§ Conventions, TASK-215), so the shared thing is the regex and the separate thing is the
        /// wording.
        /// </para>
        /// <para>
        /// Same tier and same honest limit as its siblings: this is the <b>weaker</b> fallback, used where
        /// there is no entity type to resolve against, so it cannot fix a <c>[NamedField]</c> remapping.
        /// What it guarantees is that whatever reaches <c>CommandText</c> is a single bare identifier — every
        /// measured payload carries a space, an operator, a parenthesis or a statement separator — and that
        /// a bare identifier naming no column is at worst a database error, which is a wrong answer that
        /// reports itself.
        /// </para>
        /// <para>
        /// A <c>Table.</c> qualifier is refused, as in the index sink and for a comparable reason: this
        /// framework only ever emits a qualifier where a bare alias introduces it (TASK-211), and the
        /// statements this guards introduce none.
        /// </para>
        /// </remarks>
        /// <param name="column">The column reference to validate.</param>
        /// <param name="paramName">
        /// The name of the <i>caller's</i> parameter, for <see cref="ArgumentException.ParamName"/>. Defaults
        /// to <c>"column"</c>, but a caller whose parameter is called something else should pass its own name:
        /// the same "a refusal names the door THIS caller has" rule that gives this method a message separate
        /// from <see cref="ValidateIndexFieldIdentifier"/>'s applies to the <c>ParamName</c> too, and a
        /// <c>ParamName</c> naming a parameter the caller does not have is the quiet version of the defect
        /// (§ Conventions, TASK-215).
        /// </param>
        /// <exception cref="ArgumentException">The name is blank or not a bare, unqualified identifier.</exception>
        public static string ValidateColumnIdentifier(string? column, string paramName = "column")
        {
            if (string.IsNullOrWhiteSpace(column))
            {
                throw new ArgumentException(
                    "A column reference is blank. Every interpolated column reference must name a column.",
                    paramName);
            }

            if (!_unqualifiedIdentifier.IsMatch(column!))
            {
                throw new ArgumentException(
                    $"Column '{column}' is not a plain, unqualified column identifier, and column references "
                    + "are interpolated bare into the statement. Supply a bare column name "
                    + "(a 'Table.Column' qualifier is not accepted here).",
                    paramName);
            }

            return column!;
        }

        /// <summary>
        /// The one lookup order shared by both identifier sinks — the ORDER BY keys
        /// (<see cref="ResolveOrderFields"/>) and the rule fields (<see cref="ResolveRuleField"/>).
        /// Property name first (what callers normally write), then the mapped column name (which worked
        /// before either guard existed and has to keep working, and is drawn from the same metadata so it
        /// is equally safe). Shared so the two sinks cannot drift apart: they closed the same class of
        /// defect and a consumer should not have to learn two rules.
        /// <para>
        /// <c>internal</c>, not <c>private</c>: a third interpolated-identifier sink (a GROUP BY or HAVING
        /// builder under <c>SQL/Connectors</c>, say) has to be able to *call* this, or it will rediscover
        /// the lookup — which is precisely the outcome the § Conventions rule was written to prevent. It
        /// stays internal rather than public because the two public entry points above are the supported
        /// surface; a new sink lives in this assembly.
        /// </para>
        /// </summary>
        internal static string? ResolveFieldNameIn(IReadOnlyList<Tables.Table> tables, string key, bool withTableName)
            => FindFieldIn(tables, key)?.GetSelectName(withTableName);

        /// <summary>The field <see cref="ResolveFieldNameIn"/> resolves <paramref name="key"/> to, in the same lookup order.</summary>
        /// <remarks>Internal since TASK-1123: <c>Update(Table, values)</c> needs the field itself, for its stored form.</remarks>
        internal static Fields.AbstractField? FindFieldIn(IReadOnlyList<Tables.Table> tables, string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            foreach (var table in tables)
            {
                var field = table.GetFieldByPropertyName(key);
                if (field != null)
                {
                    return field;
                }
            }

            foreach (var table in tables)
            {
                var field = table.Fields?.Values
                    .FirstOrDefault(f => f.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
                if (field != null)
                {
                    return field;
                }
            }

            return null;
        }

        /// <summary>
        /// TASK-864 — whether the column a rule field names can hold NULL, by the rule TASK-859's parser applies to a lambda's
        /// column: its CLR type can hold null and it is not declared NOT NULL or primary. A field with no entity type, or one
        /// resolved only through <see cref="ResolveFieldSelectName"/>, is taken as nullable: the <c>IS NULL</c> leg that costs
        /// is never wrong, and leaving it out on a column that does hold NULL is.
        /// </summary>
        internal static bool RuleFieldCanBeNull(Type? entityType, string field)
        {
            if (entityType == null)
            {
                return true;
            }

            var table = TryLoadTable(entityType);
            var column = table == null ? null : FindFieldIn(new[] { table }, field);
            if (column?.Property == null)
            {
                return true;
            }

            return CanBeNull(column.Property.PropertyType) && ColumnMayHoldNull(column);
        }

        /// <summary>
        /// TASK-882 — the column a rule field names on <paramref name="entityType"/>, by <see cref="FindFieldIn"/>'s lookup; null
        /// without an entity type or table metadata, where a rule's values are bound as given.
        /// </summary>
        internal static Fields.AbstractField? RuleFieldColumn(Type? entityType, string field)
        {
            var table = entityType == null ? null : TryLoadTable(entityType);
            return table == null ? null : FindFieldIn(new[] { table }, field);
        }

        /// <summary>
        /// TASK-882 — whether a rule's string operator (<c>Like</c>, <c>Contains</c>, <c>StartsWith</c>, <c>EndsWith</c>) applies to
        /// <paramref name="column"/>: a string property, or a column nothing describes (the type-less overloads).
        /// </summary>
        /// <exception cref="NotSupportedException">
        /// The column is a <c>[JsonField]</c> (TASK-1095): its text is a document, which a rule's string operator would read
        /// as text (LIKE on jsonb is refused by PostgreSQL), so it is refused as a comparison by value is.
        /// </exception>
        internal static bool RuleColumnHoldsText(Fields.AbstractField? column)
        {
            if (column is Fields.JsonColumnField)
                throw new NotSupportedException(
                    $"Column {column.Name} is a [JsonField]; a rule cannot match a JSON document as text. Query its content with SQL.");
            return column?.Property == null || UnwrapNullable(column.Property.PropertyType) == typeof(string);
        }

        /// <summary>
        /// TASK-882 — a rule value in <paramref name="column"/>'s stored form: read as a value of the property's type by
        /// <see cref="Birko.Rules.RuleValueConverter"/> (the producer the compiled rule and <c>RuleEvaluator</c> read it through),
        /// then through <see cref="Fields.AbstractField.ToStoredValue"/> (the producer an entity write and the lambda path bind
        /// through, TASK-596). False when the value has no form for the property (an unknown enum name, text that is no Guid):
        /// the rule then matches nothing, as the compiled rule does. A null, a fraction against an integral column (compared
        /// as a number, SH-M294) and any value without column metadata are bound as given.
        /// </summary>
        /// <remarks>
        /// Before (measured, TASK-882), the raw value was bound: on SQLite <c>State Equal "Active"</c> matched nothing and a
        /// Guid as text missed its row; PostgreSQL refused the statement; MySQL compared <c>'Active'</c> as 0 and matched the
        /// first member's rows.
        /// </remarks>
        internal static bool TryRuleStoredValue(Fields.AbstractField? column, object? value, out object? stored)
        {
            stored = value;
            // TASK-1094's merge gate: a rule compares a [JsonField] by value no more than a lambda filter may.
            if (column is Fields.JsonColumnField && value != null)
                throw new NotSupportedException(
                    $"Column {column.Name} is a [JsonField]; a rule cannot compare a JSON document by value. Query its content with SQL.");
            var type = column?.Property?.PropertyType;
            if (column == null || type == null || value == null || Birko.Rules.RuleValueConverter.ComparesAsFraction(value, type))
            {
                return true;
            }

            if (!Birko.Rules.RuleValueConverter.TryConvert(value, type, out var converted))
            {
                return false;
            }

            stored = column.ToStoredValue(converted);
            return true;
        }

        /// <summary>
        /// TASK-895 (the user's decision, 2026-11-10: a rule's string equality is exact, as the lambda's is) — marks a rule's
        /// <c>Equal</c> / <c>NotEqual</c> / <c>In</c> / <c>NotIn</c> leaf as <see cref="StringComparison.Ordinal"/> through
        /// <see cref="MarkOrdinalText"/>, the producer the expression parser uses, so it renders through
        /// <see cref="Conditions.SqlValueFragmentDialect.OrdinalTextEquality"/> and answers what the rule compiled to C# answers.
        /// A leaf is string equality when every value it binds is a string and the column is a string column: by its mapped
        /// property when <paramref name="entityType"/> resolves it, and taken as one when nothing says otherwise (the type-less
        /// overloads). A column known to be of another type (a number, a Guid) keeps <c>=</c>: the value is converted there.
        /// </summary>
        /// <remarks>
        /// Before (measured, TASK-895): the converter rendered <c>=</c> / <c>IN</c>, which follows the column's collation, so
        /// on MySQL 30 and on SQL Server 36 of 42 string rule cases read other rows than the compiled rule (<c>Equal "abc"</c>
        /// matched <c>ABC</c> and <c>abc </c>, <c>Equal "ss"</c> matched <c>ß</c>); SQLite and PostgreSQL were already exact.
        /// </remarks>
        /// <summary>
        /// TASK-1022 (the user's decision): resolves, against the statement's tables, an exact-text mark the rule converter
        /// placed without knowing the column's type (<see cref="MarkRuleOrdinalText"/>, the type-less overloads). On a column
        /// that is not text the mark is dropped and each value converted to the column's stored form, as the typed overload
        /// converts it (<see cref="TryRuleStoredValue"/>); a value that does not convert matches nothing, as in the compiled
        /// rule. Measured before, live on SQL Server: <c>Qty Equal "5"</c> and a Guid as text failed with "Expression type int
        /// is invalid for COLLATE clause" / "uniqueidentifier and nvarchar are incompatible". A table not loaded, a column not
        /// found, a text or char column or a value fragment is left as it is.
        /// </summary>
        internal static void ResolveTextMarksAgainst(IReadOnlyCollection<string> tableNames, IEnumerable<Conditions.Condition>? conditions)
        {
            if (conditions == null || tableNames == null || tableNames.Count == 0) return;
            List<Tables.Table>? tables = null;
            foreach (var condition in conditions)
            {
                if (condition == null) continue;
                if (condition.SubConditions != null) ResolveTextMarksAgainst(tableNames, condition.SubConditions);
                if (condition.Comparison != StringComparison.Ordinal || condition.NameFragment != null || condition.IsField
                    || condition.Type is not (Conditions.ConditionType.Equal or Conditions.ConditionType.In) && !IsOrdering(condition.Type)
                    || string.IsNullOrEmpty(condition.Name) || condition.Values == null) continue;
                tables ??= tableNames.Select(TryFindLoadedTable).Where(t => t != null).Select(t => t!).ToList();
                if (tables.Count == 0) return;
                var dot = condition.Name!.LastIndexOf('.');
                var column = FindFieldIn(tables, dot > 0 ? condition.Name.Substring(dot + 1) : condition.Name);
                var type = column?.Property?.PropertyType;
                // A char is stored as text too (the parser marks its equality exact, TASK-1025), so only other types are resolved.
                if (column == null || type == null || UnwrapNullable(type) == typeof(string) || UnwrapNullable(type) == typeof(char)) continue;

                condition.Comparison = null;
                var converted = new List<object?>();
                foreach (var value in condition.Values.Cast<object?>())
                {
                    if (value == null) { converted.Add(null); continue; }
                    if (TryRuleStoredValue(column, value, out var stored)) converted.Add(stored);
                }
                if (converted.Count == 0)
                {
                    // TASK-916: an ordering whose value does not convert matches nothing under any negation, as the compiled rule.
                    if (IsOrdering(condition.Type)) condition.IsNot = false;
                    condition.Type = Conditions.ConditionType.In; // an empty IN: matches nothing, its negation everything
                    condition.Values = Array.Empty<object>();
                }
                else
                {
                    condition.Values = converted.ToArray();
                }
            }
        }

        /// <summary>TASK-916: the four ordering condition types.</summary>
        private static bool IsOrdering(Conditions.ConditionType type)
            => type is Conditions.ConditionType.Greather or Conditions.ConditionType.GreatherAndEqual
                or Conditions.ConditionType.Less or Conditions.ConditionType.LessAndEqual;

        /// <summary>A loaded table whose name is <paramref name="name"/> (ordinal, ignoring case), or null.</summary>
        /// <summary>TASK-1028: every loaded table (one per mapped type) whose name is <paramref name="name"/>.</summary>
        internal static IEnumerable<Tables.Table> LoadedTablesNamed(string name)
            => _tableCache.Values.Where(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        internal static Tables.Table? TryFindLoadedTable(string name)
            => _tableCache.Values.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        internal static void MarkRuleOrdinalText(Conditions.Condition condition, Type? entityType, string field)
        {
            if (condition.Values == null) return;
            var values = condition.Values.Cast<object?>().Where(v => v != null).ToList();
            if (values.Count == 0 || !values.All(v => v is string)) return;

            var table = entityType == null ? null : TryLoadTable(entityType);
            var columnType = table == null ? null : FindFieldIn(new[] { table }, field)?.Property?.PropertyType;
            if (columnType != null && UnwrapNullable(columnType) != typeof(string)) return;
            if (IsOrdering(condition.Type))
            {
                // TASK-916: a string ordering of a rule, rendered by ComparisonConditionStrategy through the provider's Ordinal key.
                if (condition.SubConditions?.Any() != true && condition.Comparison == null) condition.Comparison = StringComparison.Ordinal;
                return;
            }
            MarkOrdinalText(condition, typeof(string));
        }
    }
}
