using System.Data.Common;
using System.Linq;
using System.Text;

namespace Birko.Data.SQL.Connectors.Strategies
{
    /// <summary>
    /// Strategy for handling IN clause conditions
    /// </summary>
    public class InConditionStrategy : IConditionStrategy
    {
        public bool CanHandle(Conditions.ConditionType type)
        {
            return type == Conditions.ConditionType.In;
        }

        public string BuildSql(Conditions.Condition condition, DbCommand command, SqlBuilderContext context)
        {
            if (condition == null)
                throw new ArgumentNullException(nameof(condition));

            if (string.IsNullOrEmpty(condition.Name))
                throw new InvalidOperationException("Condition name cannot be null or empty");

            // An EMPTY value set must not render as `Col IN ()`. That is a syntax error on PostgreSQL and
            // MSSQL; SQLite's grammar happens to permit it and treats it as always-false, so the defect is
            // invisible to a SQLite-only test environment while being a hard failure on two of the four
            // supported providers. The two halves are NOT symmetric:
            //   · empty IN     → matches nothing    → always false → rendered as the `1 = 0` constant
            //   · empty NOT IN → matches everything → reduced away by the caller, never rendered
            //
            // TASK-137: the always-true half used to render `1 = 1`, and that was wrong twice over. `1 = 1` is
            // the signature of `' OR 1=1--`, so emitting it during normal operation trains operators to scroll
            // past the pattern they are supposed to react to — and, far worse, it is a non-empty WHERE that
            // constrains nothing, so it satisfied AddRequiredWhere's whole-table guard. Measured before the
            // fix: `Delete(x => !empty.Contains(x.Col))` left 0 of 3 rows and threw nothing.
            //
            // An always-true term has no rendering here BY DESIGN — `A AND TRUE` is `A`, so
            // AbstractConnectorBase.IsAlwaysTrueCondition reduces it away one layer up, where the surrounding
            // AND/OR context (and the negation of an enclosing group) is known. This throws rather than
            // returning a constant or an empty string: a tautology is the defect, and an empty string would be
            // silently swallowed by a chain that then joins two separators together. Nothing in the framework
            // reaches it — ConditionDefinition skips such terms before BuildSingleCondition is called.
            if (!HasAnyValue(condition.Values))
            {
                if (!condition.IsNot)
                    return Connectors.AbstractConnectorBase.AlwaysFalseSql;

                throw new InvalidOperationException(
                    $"An empty NOT IN on '{condition.Name}' matches every row and has no SQL rendering: "
                        + "it must be reduced away by the enclosing chain, which "
                        + $"{nameof(Connectors.AbstractConnectorBase)}."
                        + $"{nameof(Connectors.AbstractConnectorBase.IsAlwaysTrueCondition)} exists to detect. "
                        + "Render the condition tree through ConditionDefinition rather than calling this "
                        + "strategy directly. (TASK-137: it previously rendered `1 = 1`, which satisfied the "
                        + "whole-table write guard with a tautology.)");
            }

            // TASK-1017: Contains(column, StringComparer.OrdinalIgnoreCase), one exact match per value (the form
            // string.Equals(column, value, OrdinalIgnoreCase) renders, TASK-869). NULL on a NULL operand, as IN is: the parser
            // adds the NULL legs (TASK-859) and has already moved a null value out of the list.
            if (condition.Comparison == System.StringComparison.OrdinalIgnoreCase)
                return BuildIgnoreCase(condition, command, context);

            var op = condition.IsNot ? " NOT IN " : " IN ";
            var items = BuildInItems(condition, command, context);

            // TASK-873: a string list the parser marked compares as C# does, not by the column's collation.
            if (condition.Comparison == System.StringComparison.Ordinal)
                return context.Dialect.OrdinalTextEquality(condition.Name!, items,
                    condition.IsField ? null : condition.Values!.Cast<object?>().ToArray(), condition.IsNot);

            return $"{condition.Name}{op}({string.Join(", ", items)})";
        }

        /// <summary>
        /// True when the condition carries at least one value. `Values` is a non-generic IEnumerable, so this
        /// enumerates rather than reading a Count — it stops at the first element.
        /// </summary>
        private static bool HasAnyValue(System.Collections.IEnumerable? values)
        {
            if (values == null) return false;
            foreach (var _ in values) return true;
            return false;
        }

        private static string BuildIgnoreCase(Conditions.Condition condition, DbCommand command, SqlBuilderContext context)
        {
            if (condition.IsField)
                throw new NotSupportedException(
                    "Cannot translate a Contains with StringComparer.OrdinalIgnoreCase over values read from the row to SQL: "
                    + "compare against a list of values.");
            var index = 0;
            string Bind(object value)
            {
                var name = context.GenerateParameterName(condition.Name!, index++, command);
                context.AddParameter(command, name, value);
                return name;
            }

            var terms = new List<string>();
            foreach (var value in condition.Values!)
            {
                if (value is not string text)
                    throw new NotSupportedException(
                        "Cannot translate a Contains with StringComparer.OrdinalIgnoreCase to SQL over a value that is not a string.");
                terms.Add(context.Dialect.StringMatch(Conditions.ConditionType.TextEqual, condition.Name!, text,
                    System.StringComparison.OrdinalIgnoreCase, Bind));
            }
            var sql = BalancedOr(terms, 0, terms.Count);
            return condition.IsNot ? $"NOT ({sql})" : sql;
        }

        /// <summary>
        /// The terms OR-ed as a balanced tree, so its depth is about log2 of the count. A flat chain of 1503 terms passed
        /// SQLite's expression-depth limit of 1000 (measured: "Expression tree is too large").
        /// </summary>
        private static string BalancedOr(IReadOnlyList<string> terms, int start, int count)
        {
            if (count == 1) return terms[start];
            var half = count / 2;
            return $"({BalancedOr(terms, start, half)} OR {BalancedOr(terms, start + half, count - half)})";
        }

        /// <summary>Each value of the list: its bound parameter's name, or for an <c>IsField</c> condition the SQL itself.</summary>
        private static List<string> BuildInItems(Conditions.Condition condition, DbCommand command, SqlBuilderContext context)
        {
            var items = new List<string>();
            if (condition.Values == null) return items;

            int i = 0;
            foreach (var item in condition.Values)
            {
                if (!condition.IsField)
                {
                    var paramName = context.GenerateParameterName(condition.Name!, i, command);
                    context.AddParameter(command, paramName, item);
                    items.Add(paramName);
                }
                else
                {
                    items.Add(item?.ToString() ?? "NULL");
                }

                i++;
            }
            return items;
        }
    }
}
