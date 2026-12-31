using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Linq.Expressions;
using System.Text;

namespace Birko.Data.SQL.Connectors
{
    public abstract partial class AbstractConnector
    {

        // TASK-110: the expression-keyed overloads pass the PROPERTY name, not a pre-resolved select name.
        // Resolution happens once, in the Tables.Table funnel below, so there is a single place where an
        // ORDER BY key is checked against real column metadata and a single place to keep correct.
        public IEnumerable<object> Select<T, P>(Type type, LambdaExpression? expr = null, IDictionary<Expression<Func<T, P>>, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            foreach (var o in Select(type, (expr != null) ? DataBase.ParseConditionExpression(expr) : null, orderFields?.ToDictionary(x => DataBase.GetField(x.Key).Property.Name, x => x.Value), limit, offset))
            {
                yield return o;
            }
        }

        public IEnumerable<object> Select(Type type, LambdaExpression? expr = null, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            foreach (var o in Select(type, (expr != null) ? DataBase.ParseConditionExpression(expr) : null, orderFields, limit, offset))
            {
                yield return o;
            }
        }

        public IEnumerable<object> Select<T, P>(Type[] types, LambdaExpression? expr = null, IDictionary<Expression<Func<T, P>>, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            foreach (var o in Select(types, (expr != null) ? DataBase.ParseConditionExpression(expr) : null, orderFields?.ToDictionary(x => DataBase.GetField(x.Key).Property.Name, x => x.Value), limit, offset))
            {
                yield return o;
            }
        }

        public IEnumerable<object> Select(Type[] types, LambdaExpression expr, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            foreach (var item in Select(types, (expr != null) ? DataBase.ParseConditionExpression(expr) : null, orderFields, limit, offset))
            {
                yield return item;
            }
        }

        public IEnumerable<object> Select(Type type, IEnumerable<Conditions.Condition>? conditions = null, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            foreach (var items in Select(new[] { type }, conditions, orderFields, limit, offset))
            {
                yield return items.FirstOrDefault()!;
            }
        }

        public IEnumerable<IEnumerable<object>> Select(IEnumerable<Type> types, IEnumerable<Conditions.Condition>? conditions = null, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            if (types == null)
            {
                yield break;
            }

            // Materialize once; pre-load factories and fields outside the per-row loop.
            var typeArray = types.ToArray();
            var factories = typeArray.Select(DataBase.GetOrCreateInstanceFactory).ToArray();
            var fieldSets = typeArray.Select(DataBase.LoadFields).ToArray();

            foreach (var set in Select(typeArray.Select(LoadUsableTable).ToArray(), (_, reader) =>
            {
                var index = 0;
                List<object> objects = new();
                for (int ti = 0; ti < typeArray.Length; ti++)
                {
                    var data = factories[ti]();
                    index = DataBase.Read(fieldSets[ti], reader, data, index);
                    objects.Add(data);
                }
                return objects.AsEnumerable();
            }, conditions, orderFields, limit, offset))
            {
                yield return set;
            }
        }

        public IEnumerable<IEnumerable<object>> Select(IEnumerable<Tables.Table> tables, Func<IDictionary<int, string>, DbDataReader, IEnumerable<object>>? transformFunction = null, IEnumerable<Conditions.Condition>? conditions = null, IDictionary<string, bool>? orderFields = null, int? limit = null, int? offset = null)
        {
            if (tables == null)
            {
                yield break;
            }
            Dictionary<int, string> fields = new Dictionary<int, string>();
            int i = 0;
            foreach (var table in tables.Where(x => x != null))
            {
                RequireUsableTable(table); // TASK-891
                var tablefields = table.GetSelectFields(true);
                foreach (var kvp in tablefields)
                {
                    fields.Add(i, kvp.Value);
                    i++;
                }
            }

            // TASK-110 (SH-H003 / SH-M022): the last layer that still has column metadata — the overload
            // below takes bare table-name strings. Every read funnels through here, so resolving here is
            // what makes the ORDER BY clause unreachable from caller-supplied text.
            orderFields = ExactOrderFields(tables, orderFields);   // TASK-1150 / TASK-1158: resolved, then in C#'s order

            foreach (var item in Select(tables.Where(x => x != null).Select(x => x.Name), fields, transformFunction != null ? (reader) => transformFunction(fields, reader) : null, conditions, orderFields, limit, offset))
            {
                yield return item;
            }

        }

        /// <summary>
        /// The read funnel. TASK-833: an <c>IN</c> list past the provider's limit (or the chunk size) is read chunk after
        /// chunk and the rows are the union; a list that cannot be split is refused past the limit, before anything runs.
        /// A chunked read outside a transaction is not a single snapshot: a write committed between two chunks can be seen
        /// by one and not the other.
        /// </summary>
        // TASK-1168 (the user's decision): protected. It takes table names, select fields and ORDER BY keys as SQL text, for the
        // connector's own callers, which pass resolved or rendered terms; public, a caller's key reached the SQL as written.
        protected IEnumerable<IEnumerable<object>> Select(
            IEnumerable<string> tableNames,
            IDictionary<int, string> fields,
            Func<DbDataReader, IEnumerable<object>>? transformFunction = null,
            IEnumerable<Conditions.Condition>? conditions = null, 
            IDictionary<string, bool>? orderFields = null, 
            int? limit = null, 
            int? offset = null
        )
        {
            if (!(tableNames?.Any(x => !string.IsNullOrEmpty(x)) ?? false))
            {
                yield break;
            }
            var names = tableNames.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
            var terms = conditions?.ToList();
            RequireUsableStatementColumns(names, null, terms); // TASK-891

            // TASK-833: a list past the provider's limit (or the chunk size) is read chunk after chunk; the rows are the
            // union. Refused before the reader runs, whose exception path would re-wrap it.
            var plan = PlanInListChunks("read", terms,
                (command, chunk) => CreateSelectCommand(command, names, fields, chunk, orderFields, limit, offset),
                SortOrPageReason(orderFields, limit, offset));
            plan.ThrowIfRefused();

            foreach (var chunk in plan.Statements(terms))
            {
                foreach (var item in RunReaderCommand((command) => {
                    command = CreateSelectCommand(command, names, fields, chunk, orderFields, limit, offset);
                }, transformFunction!))
                {
                    yield return item;
                }
            }
        }
    }
}
