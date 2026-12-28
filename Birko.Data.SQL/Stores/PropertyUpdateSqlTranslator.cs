using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.Stores;

namespace Birko.Data.SQL.Stores
{
    /// <summary>
    /// Renders a <see cref="PropertyUpdate{T}"/> as the SET fragments of one UPDATE statement, for the connector's
    /// <c>isExpressionValues: true</c> path. Shared by the sync and async bulk stores so the two cannot drift.
    /// Column names come from table metadata and are emitted bare (rule 17); the connector quotes the table.
    /// </summary>
    internal static class PropertyUpdateSqlTranslator
    {
        internal static (Connectors.SetClauses Fields, Dictionary<string, object> Values) Translate<T>(
            PropertyUpdate<T> updates, Connectors.AbstractConnectorBase connector)
            where T : Models.AbstractModel
        {
            // TASK-849: each clause is added with the column it writes, which the IN-list chunk planner reads.
            var fields = new Connectors.SetClauses();
            var values = new Dictionary<string, object>();
            var columnPositions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var columnMembers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = 0;
            foreach (var assignment in updates.Assignments)
            {
                var field = SQL.DataBase.GetFieldFromLambda(assignment.Property);
                var column = field.Name;

                // SH-M030 (TASK-170): two Sets of one property added one parameter twice and threw, where the portable
                // path applies them in order (the last wins). The same rule here. Two DIFFERENT properties mapped onto
                // one column are no such sequence, so they are refused.
                if (columnPositions.TryGetValue(column, out var earlier))
                {
                    if (columnMembers[column] != assignment.MemberPath)
                        throw new InvalidOperationException(
                            $"'{columnMembers[column]}' and '{assignment.MemberPath}' both map to column {column}; an update cannot set it twice.");
                    fields.Remove(earlier);
                    foreach (var key in values.Keys.Where(k => k == Connectors.AbstractConnector.SetParameterName(column)
                                 || k.StartsWith(Connectors.AbstractConnector.SetParameterName(column) + "_", StringComparison.Ordinal)).ToList())
                        values.Remove(key);
                }
                columnPositions[column] = i;
                columnMembers[column] = assignment.MemberPath;
                var parameter = Connectors.AbstractConnector.SetParameterName(column);
                var expression = assignment.Match(
                    // Through the field's own conversion, exactly as an entity write (TASK-596).
                    // TASK-515: each value as the provider stores it in the column (SQLite fits a declared decimal).
                    set => Bind(parameter, parameter, connector.FitStoredValue(field, field.ToStoredValue(set.Value))),
                    increment => Bind(connector.FitStoredExpression(field, connector.IncrementExpression(field, column, parameter)), parameter, increment.Delta),
                    computed => connector.FitStoredExpression(field, Render(computed.Value, typeof(T), connector, parameter, values)));
                fields.Add(i, column, expression);
                i++;
            }
            return (fields, values);

            string Bind(string fragment, string parameter, object? value)
            {
                values.Add(parameter, value ?? DBNull.Value);
                return fragment;
            }
        }

        /// <summary>
        /// TASK-826 — a computed set's formula as SQL: columns bare from table metadata (rule 17), every constant a
        /// parameter named after the target column, each step through the connector's dialect.
        /// </summary>
        private static string Render(ComputedValue value, Type modelType, Connectors.AbstractConnectorBase connector, string parameter,
            Dictionary<string, object> values)
            => value.Match(
                column =>
                {
                    // The same resolution as the assignment's own target (GetFieldFromLambda), so a renamed or inherited
                    // column is read where it is written.
                    var x = System.Linq.Expressions.Expression.Parameter(modelType, "x");
                    var lambda = System.Linq.Expressions.Expression.Lambda(System.Linq.Expressions.Expression.Property(x, column.Property), x);
                    return SQL.DataBase.GetFieldFromLambda(lambda).Name;
                },
                constant =>
                {
                    var name = parameter + "_" + values.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    while (values.ContainsKey(name)) name += "x";
                    values.Add(name, constant.Value);
                    return name;
                },
                binary => connector.ComputedArithmetic(binary.Operator,
                    Render(binary.Left, modelType, connector, parameter, values), Render(binary.Right, modelType, connector, parameter, values)),
                round => connector.ComputedRound(Render(round.Operand, modelType, connector, parameter, values), round.Digits, round.Mode));
    }
}
