using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.SQL.Conditions;
using Birko.Data.SQL.Fields;

namespace Birko.Data.SQL.Tables
{
    public class View
    {
        public string? Name { get; internal set; }
        public IEnumerable<Table> Tables { get; private set; } = null!;
        public IEnumerable<Conditions.Join>? Join { get; private set; }

        /// <summary>
        /// Controls how queries for this view are executed.
        /// </summary>
        public ViewQueryMode QueryMode { get; internal set; } = ViewQueryMode.OnTheFly;

        public View(IEnumerable<Table>? tables = null, IEnumerable<Conditions.Join>? join = null, string? name = null)
        {
            Tables = tables!;
            Join = join;
            Name = name;
            // CR-M147: derive a name from the table names ONLY when the caller supplied none — the
            // guard was inverted, so an explicit `name` was silently overwritten by the concatenation.
            if (string.IsNullOrEmpty(name) && Tables != null && Tables.Any())
            {
                Name = string.Join(string.Empty, Tables.Select(x => x.Name).Where(x => !string.IsNullOrEmpty(x)).Distinct());
            }
        }

        public View AddTable(Table table)
        {
            return AddTable(table.Name, table.Type, table.Fields.Values);
        }

        public View AddTable(string tableName, Type tableType, IEnumerable<Fields.AbstractField> fields)
        {
            if (fields != null && fields.Any())
            {
                foreach (var field in fields)
                {
                    AddField(tableName, tableType, field);
                }
            }
            return this;
        }

        /// <param name="name">
        /// Overrides the dictionary key. Leave null to use the field's <b>view property</b> — see the
        /// remarks on <see cref="ViewFieldKey"/> for why that, and not the source column, is the identity.
        /// </param>
        public View AddField(string tableName, Type tableType, AbstractField field, string? name = null)
        {
            if (!string.IsNullOrEmpty(tableName) && field != null)
            {
                Table? table = null;
                if (Tables != null && Tables.Any() && Tables.Any(x => x.Name == tableName))
                {
                    table = Tables.FirstOrDefault(x => x.Name == tableName)!;
                }
                else
                {
                    table = new Table()
                    {
                        Name = tableName,
                        Type = tableType
                    };
                    Tables = (Tables == null) ? new[] { table } : Tables.Concat(new[] { table });
                }
                if (table!.Fields == null)
                {
                    table.Fields = new Dictionary<string, AbstractField>();
                }
                var fieldName = (!string.IsNullOrEmpty(name)) ? name : ViewFieldKey(field);
                if (!table.Fields.TryGetValue(fieldName, out var existing))
                {
                    field.Table = table;
                    table.Fields.Add(fieldName, field);
                }
                else if (!IsSameField(existing, field))
                {
                    // TASK-207. The backstop, not the fix: keying by the view property above means the two
                    // reachable collision shapes cannot occur any more. This catches a key presented by a
                    // caller that supplied its own `name`, or by `AddTable`, whose source fields carry the
                    // source property rather than a view property.
                    throw new Birko.Data.Exceptions.FieldAttributeException(
                        $"View field key '{fieldName}' on table '{table.Name}' is already taken by "
                        + $"'{Describe(existing)}' and cannot also hold '{Describe(field)}'. "
                        + "Two view fields resolved to one key; the second would previously have been "
                        + "dropped with no column, no error and no log entry, reading back as default(T).");
                }
                // else: an idempotent re-add of a field already present. Two paths do this legitimately —
                // LoadView's multi-LoadField loop and (the one that makes
                // reference equality useless here) its outer `foreach (ViewAttribute attr in attrs)` loop:
                // ViewAttribute is AllowMultiple = true, so a three-table view re-runs the whole per-property
                // field loop and re-presents every field as a FRESH AbstractField instance.
            }
            return this;
        }

        /// <summary>
        /// The key a view field is stored under: the <b>view property it populates</b>, falling back to the
        /// field's own name when no property is attached.
        /// <para>
        /// TASK-129 keyed aggregates this way after two <c>Sum</c>s on one table — both keyed <c>"SUM"</c>,
        /// the SQL function name — silently produced one column. It left non-aggregates keyed on
        /// <see cref="AbstractField.Name"/>, the <i>source column</i>, which kept two collision shapes alive
        /// (TASK-207): two view properties projecting one source column, and — newly, because the two
        /// namespaces then shared one key space — an aggregate whose view property happened to match a
        /// neighbouring column's source name. Both are gone once every field is identified by the property
        /// it populates, which is unique on a CLR type by construction.
        /// </para>
        /// <para>
        /// Safe to change because nothing reads this key as a column name: the persistent read
        /// (<see cref="GetPersistentViewSelectFields"/>) and the sort key both go through the field, the
        /// aggregate alias uses the key only as a fallback when <c>Property</c> is unset, and
        /// <c>Table.GetField(string)</c> has no callers.
        /// </para>
        /// </summary>
        private static string ViewFieldKey(AbstractField field)
            => field.Property != null ? field.Property.Name : field.Name;

        /// <summary>
        /// Whether an incoming field is the one already stored under its key — i.e. a re-add rather than a
        /// collision. Compared by value, not by reference: the multi-<c>[View]</c> loop re-presents every
        /// field as a new instance, so <c>ReferenceEquals</c> alone would report every such view as broken.
        /// </summary>
        private static bool IsSameField(AbstractField existing, AbstractField incoming)
            => ReferenceEquals(existing, incoming)
               || (existing.GetType() == incoming.GetType()
                   && existing.Name == incoming.Name
                   && existing.IsAggregate == incoming.IsAggregate
                   && existing.Property?.Name == incoming.Property?.Name
                   && existing.Property?.DeclaringType == incoming.Property?.DeclaringType);

        private static string Describe(AbstractField field)
            => field.Property != null
                ? $"{field.Property.DeclaringType?.Name}.{field.Property.Name} ({field.Name})"
                : field.Name;

        public View AddJoin(IEnumerable<Conditions.Join> conditions)
        {
            if (conditions != null && conditions.Any())
            {
                foreach (var condition in conditions)
                {
                    AddJoin(condition);
                }
            }
            return this;
        }

        public View AddJoin(Conditions.Join condition)
        {
            if (condition != null)
            {
                if (Join == null)
                {
                    Join = new[] { condition };
                }
                else if (Join.Any(x => x.Left == condition.Left && x.Right == condition.Right && x.JoinType == condition.JoinType))
                {
                    var join = Join.FirstOrDefault(x => x.Left == condition.Left && x.Right == condition.Right && x.JoinType == condition.JoinType);
                    if (join != null)
                    {
                        join.AddConditions(condition.Conditions);
                    }
                }
                else
                {
                    Join = Join.Concat(new[] { condition });
                }
            }
            return this;
        }

        /// <param name="aggregateAlias">
        /// Whether aggregate projections carry their <c>as &lt;ViewProperty&gt;</c> suffix. The DDL builder
        /// passes false and appends its own quoted alias instead (TASK-129) — see
        /// <see cref="Birko.Data.SQL.Tables.Table.GetSelectFields"/>.
        /// </param>
        /// <param name="dialect">The provider the aggregates are rendered for (TASK-892); null for the portable form.</param>
        public IDictionary<int, string> GetSelectFields(bool notAggregate = false, bool aggregateAlias = true, Func<string, string>? quoteTable = null,
            Conditions.SqlValueFragmentDialect? dialect = null)
            => Number(Columns(notAggregate).Select(c => Table.SelectExpression(c, true, aggregateAlias, quoteTable, dialect)));

        /// <summary>
        /// TASK-911: the view's <c>GROUP BY</c> terms: every non-aggregate column, as <see cref="GetSelectFields"/> names it with
        /// <c>notAggregate</c>, and after a string column its exact form, through
        /// <see cref="Conditions.SqlValueFragmentDialect.OrdinalGroupTerms"/>, so the view's groups are exactly C#'s (Ordinal)
        /// whatever the column's collation merges. The one producer for the on-the-fly SELECT, its count and the persistent
        /// DDL (<c>ViewSelectSqlBuilder</c>, which the migration generator shares). A null <paramref name="dialect"/> renders
        /// the columns alone. Measured before: SQL Server and MySQL merged case twins and <c>ß</c> with <c>ss</c>, and SQL
        /// Server a trailing space and U+E000 / U+1F600 with <c>""</c>, on the fly and persistent.
        /// </summary>
        public IDictionary<int, string> GetGroupByFields(Func<string, string>? quoteTable = null, Conditions.SqlValueFragmentDialect? dialect = null)
            => Number(Columns(notAggregate: true).SelectMany(c =>
            {
                var column = Table.SelectExpression(c, true, true, quoteTable, dialect);
                return dialect != null && IsStringGroupKey(c.Value) ? dialect.OrdinalGroupTerms(column) : (IEnumerable<string>)new[] { column };
            }));

        /// <summary>
        /// TASK-911: whether a view column is grouped as a string, so exactly: its view property holds a string, as TASK-909
        /// decides a string row key.
        /// </summary>
        internal static bool IsStringGroupKey(AbstractField field) => IsTextType(field.Property?.PropertyType);

        /// <summary>
        /// TASK-913: a <c>string</c> or a <c>char</c> (stored as text, and following the collation on SQL Server and MySQL
        /// like a string: <c>'a'</c> grouped with <c>'A'</c>), nullable or not.
        /// </summary>
        internal static bool IsTextType(Type? type)
            => type != null && (Nullable.GetUnderlyingType(type) ?? type) is var t && (t == typeof(string) || t == typeof(char));

        /// <summary>
        /// The fields in SELECT order; a row reader reads field <c>i</c> at ordinal <c>i</c>. It enumerates the same
        /// <see cref="Columns"/> as <see cref="GetSelectFields"/> and <see cref="GetPersistentViewSelectFields"/>.
        /// </summary>
        internal IEnumerable<AbstractField> GetTableFields(bool notAggregate = false)
            => Columns(notAggregate).Select(c => c.Value).ToList();

        /// <summary>
        /// The view's columns in projection order: each table's, in table order. TASK-887: the SELECT list, the
        /// persistent column list and the row reader each walked the tables on their own; they agreed only because each
        /// walk happened to be the same. They now share this one.
        /// </summary>
        private IEnumerable<KeyValuePair<string, AbstractField>> Columns(bool notAggregate = false)
            => (Tables ?? Enumerable.Empty<Table>()).Where(t => t != null).SelectMany(t => t.Columns(notAggregate));

        private static IDictionary<int, string> Number(IEnumerable<string> columns)
        {
            var result = new Dictionary<int, string>();
            foreach (var column in columns)
            {
                result.Add(result.Count, column);
            }
            return result;
        }

        public bool HasAggregateFields()
        {
            return Tables?.Any(x => x?.HasAggregateFields() ?? false) ?? false;
        }

        /// <summary>
        /// Gets column names for querying a persistent view (no table prefix, just column names).
        /// Non-aggregate columns use the field Name (the source column). Aggregate columns use the
        /// view-property name to match the AS alias emitted by <c>ViewSelectSqlBuilder</c> — the aggregate
        /// function name would collide across two aggregates of the same function (CR-L195).
        /// </summary>
        public IDictionary<int, string> GetPersistentViewSelectFields()
            // TASK-209: the VIEW PROPERTY for every column, not just aggregates. Non-aggregates used
            // to read back under their SOURCE column name, which broke two ways at once — the DDL
            // creates the column under the view property (so the name was simply wrong), and two view
            // properties over one source column produced the SAME name twice, so the persistent read
            // (which selects by name) bound both to the first column. TASK-207 measured that as
            // `SELECT … , VkOrders.Total, SUM(VkOrders.Amount) AS "Total"` returning 70 for an
            // aggregate whose answer was 5.
            => Number(Columns().Select(c => c.Value.Property != null ? c.Value.Property.Name : c.Value.Name));
    }
}
