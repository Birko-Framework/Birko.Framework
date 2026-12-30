using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.Stores;

namespace Birko.Data.Views;

/// <summary>
/// Fluent builder for defining cross-platform views.
/// <typeparamref name="TView"/> is the view result type (the projection shape).
/// </summary>
public class ViewDefinitionBuilder<TView> where TView : class
{
    private string? _name;
    private ViewQueryMode _queryMode = ViewQueryMode.OnTheFly;
    private Type? _primarySource;
    private readonly List<FieldSelector> _fields = new();
    private readonly List<JoinClause> _joins = new();
    private readonly List<AggregateClause> _aggregates = new();
    private readonly List<GroupByClause> _groupBy = new();
    private Dictionary<string, object>? _hints;

    /// <summary>Sets the persistent view name (required for Persistent/Auto modes).</summary>
    public ViewDefinitionBuilder<TView> HasName(string name)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
        return this;
    }

    /// <summary>Sets the query execution mode.</summary>
    public ViewDefinitionBuilder<TView> HasQueryMode(ViewQueryMode mode)
    {
        _queryMode = mode;
        return this;
    }

    /// <summary>Declares the primary source entity.</summary>
    public ViewDefinitionBuilder<TView> From<TSource>() where TSource : class
    {
        _primarySource = typeof(TSource);
        return this;
    }

    /// <summary>
    /// Selects a field from a source entity, mapped to a view property. The source may be a nested member path
    /// (<c>r =&gt; r.Sub.X</c>), recorded whole in <see cref="FieldSelector.SourcePath"/> (TASK-843); a provider that
    /// cannot read it refuses the definition by name.
    /// </summary>
    public ViewDefinitionBuilder<TView> Select<TSource, TProp>(
        Expression<Func<TSource, TProp>> sourceProperty,
        Expression<Func<TView, TProp>> viewProperty) where TSource : class
    {
        var sourcePath = GetMemberPath(sourceProperty);
        var viewName = GetMemberName(viewProperty, "View property");
        _fields.Add(new FieldSelector(typeof(TSource), sourcePath, viewName));
        return this;
    }

    /// <summary>Joins another source entity.</summary>
    public ViewDefinitionBuilder<TView> Join<TLeft, TRight, TKey>(
        Expression<Func<TLeft, TKey>> leftKey,
        Expression<Func<TRight, TKey>> rightKey,
        JoinType joinType = JoinType.Inner) where TLeft : class where TRight : class
    {
        var leftProp = GetMemberName(leftKey, "Join key");
        var rightProp = GetMemberName(rightKey, "Join key");
        _joins.Add(new JoinClause(typeof(TLeft), typeof(TRight), leftProp, rightProp, joinType));
        return this;
    }

    /// <summary>Adds a LeftOuter join (convenience).</summary>
    public ViewDefinitionBuilder<TView> LeftJoin<TLeft, TRight, TKey>(
        Expression<Func<TLeft, TKey>> leftKey,
        Expression<Func<TRight, TKey>> rightKey) where TLeft : class where TRight : class
    {
        return Join(leftKey, rightKey, JoinType.LeftOuter);
    }

    /// <summary>Groups by a source field.</summary>
    public ViewDefinitionBuilder<TView> GroupBy<TSource, TProp>(
        Expression<Func<TSource, TProp>> property) where TSource : class
    {
        var propName = GetMemberName(property, "GroupBy key");
        _groupBy.Add(new GroupByClause(typeof(TSource), propName));
        return this;
    }

    /// <summary>Adds an aggregate operation.</summary>
    public ViewDefinitionBuilder<TView> Aggregate<TSource, TProp>(
        AggregateFunction function,
        Expression<Func<TSource, TProp>> sourceProperty,
        Expression<Func<TView, TProp>> viewProperty) where TSource : class
    {
        var sourceName = GetMemberName(sourceProperty, "Aggregate source");
        var viewName = GetMemberName(viewProperty, "View property");
        _aggregates.Add(new AggregateClause(function, typeof(TSource), sourceName, viewName));
        return this;
    }

    /// <summary>Count aggregate (COUNT(*) convenience).</summary>
    public ViewDefinitionBuilder<TView> Count<TSource>(
        Expression<Func<TView, int>> viewProperty) where TSource : class
    {
        var viewName = GetMemberName(viewProperty, "View property");
        _aggregates.Add(new AggregateClause(AggregateFunction.Count, typeof(TSource), null, viewName));
        return this;
    }

    /// <summary>Count aggregate returning long.</summary>
    public ViewDefinitionBuilder<TView> Count<TSource>(
        Expression<Func<TView, long>> viewProperty) where TSource : class
    {
        var viewName = GetMemberName(viewProperty, "View property");
        _aggregates.Add(new AggregateClause(AggregateFunction.Count, typeof(TSource), null, viewName));
        return this;
    }

    /// <summary>Sum aggregate.</summary>
    public ViewDefinitionBuilder<TView> Sum<TSource, TProp>(
        Expression<Func<TSource, TProp>> sourceProperty,
        Expression<Func<TView, TProp>> viewProperty) where TSource : class
    {
        return Aggregate(AggregateFunction.Sum, sourceProperty, viewProperty);
    }

    /// <summary>Avg aggregate.</summary>
    public ViewDefinitionBuilder<TView> Avg<TSource, TProp>(
        Expression<Func<TSource, TProp>> sourceProperty,
        Expression<Func<TView, TProp>> viewProperty) where TSource : class
    {
        return Aggregate(AggregateFunction.Avg, sourceProperty, viewProperty);
    }

    /// <summary>Min aggregate.</summary>
    public ViewDefinitionBuilder<TView> Min<TSource, TProp>(
        Expression<Func<TSource, TProp>> sourceProperty,
        Expression<Func<TView, TProp>> viewProperty) where TSource : class
    {
        return Aggregate(AggregateFunction.Min, sourceProperty, viewProperty);
    }

    /// <summary>Max aggregate.</summary>
    public ViewDefinitionBuilder<TView> Max<TSource, TProp>(
        Expression<Func<TSource, TProp>> sourceProperty,
        Expression<Func<TView, TProp>> viewProperty) where TSource : class
    {
        return Aggregate(AggregateFunction.Max, sourceProperty, viewProperty);
    }

    /// <summary>Sets a platform-specific hint.</summary>
    public ViewDefinitionBuilder<TView> Hint(string key, object value)
    {
        _hints ??= new Dictionary<string, object>();
        _hints[key] = value;
        return this;
    }

    /// <summary>Validates and builds the immutable <see cref="ViewDefinition"/>.</summary>
    public ViewDefinition Build()
    {
        if (_primarySource == null)
        {
            throw new InvalidOperationException("From<TSource>() must be called to set the primary source entity.");
        }

        if (_queryMode is ViewQueryMode.Persistent or ViewQueryMode.Auto && string.IsNullOrWhiteSpace(_name))
        {
            throw new InvalidOperationException("HasName() is required for Persistent or Auto query modes.");
        }

        if (_aggregates.Count > 0 && _groupBy.Count == 0 && _fields.Count > 0)
        {
            throw new InvalidOperationException(
                "When aggregates are present, all non-aggregate selected fields must appear in GroupBy. " +
                "Call GroupBy() for each selected field, or remove Select() calls to aggregate the entire source.");
        }

        if (_aggregates.Count > 0 && _groupBy.Count > 0)
        {
            var groupByKeys = _groupBy.Select(g => $"{g.SourceType.FullName}.{g.PropertyName}").ToHashSet();
            foreach (var field in _fields)
            {
                var key = $"{field.SourceType.FullName}.{field.SourceProperty}";
                if (!groupByKeys.Contains(key))
                {
                    throw new InvalidOperationException(
                        $"Field '{field.SourceProperty}' on '{field.SourceType.Name}' is selected but not in GroupBy. " +
                        "All non-aggregate fields must be grouped when aggregates are present.");
                }
            }
        }

        // TASK-151 (SH-M412): the converse. A group key nobody selects has no view property to land in, and each
        // backend answered differently: SQL refused, Raven reduced by a key its map never emitted, Mongo grouped by
        // a field it did not project, and Cosmos and ES returned rows with no key. One portable meaning: refused.
        foreach (var grp in _groupBy)
        {
            if (!_fields.Any(f => f.SourceType == grp.SourceType && f.SourceProperty == grp.PropertyName))
            {
                throw new InvalidOperationException(
                    $"GroupBy field '{grp.PropertyName}' on '{grp.SourceType.Name}' is not selected. " +
                    "Select() it into a view property, so each row carries the key it was grouped by.");
            }
        }

        ValidateAggregates();

        // TASK-180, SH-L364: a view property is written by one selector or one aggregate. Two on one property built, and each
        // backend answered differently: SQL kept the first, Elasticsearch threw, the others overwrote.
        var duplicate = _fields.Select(f => f.ViewProperty).Concat(_aggregates.Select(a => a.ViewProperty))
            .GroupBy(p => p, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null)
        {
            throw new InvalidOperationException(
                $"View property '{duplicate.Key}' on '{typeof(TView).Name}' is written {duplicate.Count()} times. Map each view property once.");
        }

        var hints = _hints != null
            ? new Dictionary<string, object>(_hints)
            : new Dictionary<string, object>();

        // TASK-1137: copies, so the definition is immutable as documented. AsReadOnly() wrapped the builder's own lists,
        // so a builder used again after Build() changed a definition already registered or held by a store, unvalidated.
        return new ViewDefinition(
            _name,
            _queryMode,
            _primarySource,
            typeof(TView),
            _fields.ToList().AsReadOnly(),
            _joins.ToList().AsReadOnly(),
            _aggregates.ToList().AsReadOnly(),
            _groupBy.ToList().AsReadOnly(),
            hints);
    }

    private void ValidateAggregates()
    {
        var numericTypes = new HashSet<Type>
        {
            typeof(byte), typeof(sbyte), typeof(short), typeof(ushort),
            typeof(int), typeof(uint), typeof(long), typeof(ulong),
            typeof(float), typeof(double), typeof(decimal),
            typeof(byte?), typeof(sbyte?), typeof(short?), typeof(ushort?),
            typeof(int?), typeof(uint?), typeof(long?), typeof(ulong?),
            typeof(float?), typeof(double?), typeof(decimal?)
        };

        foreach (var agg in _aggregates)
        {
            // CR-L241: validate the target property EXISTS for every aggregate (Count included) — the
            // Count short-circuit used to skip this, so a Count was validated inconsistently vs Min/Max.
            var viewProp = typeof(TView).GetProperty(agg.ViewProperty);
            if (viewProp == null)
            {
                throw new InvalidOperationException(
                    $"View property '{agg.ViewProperty}' not found on '{typeof(TView).Name}'.");
            }

            // The numeric-type constraint applies only to Sum/Avg (Count/Min/Max may target any type).
            if (agg.Function is AggregateFunction.Sum or AggregateFunction.Avg
                && !numericTypes.Contains(viewProp.PropertyType))
            {
                throw new InvalidOperationException(
                    $"Aggregate {agg.Function} on '{agg.ViewProperty}' requires a numeric property type, " +
                    $"but found '{viewProp.PropertyType.Name}'.");
            }
        }
    }

    /// <summary>
    /// The member a builder call names, which must be a property of the expression's parameter itself: a join key,
    /// a group key, an aggregate's source or any view property. A nested path (<c>r.Sub.X</c>) is refused by name
    /// (TASK-843): it used to be recorded as its last segment, <c>X</c>, and every provider read that top-level field.
    /// Only <see cref="Select{TSource, TProp}"/> records a nested source path.
    /// </summary>
    private static string GetMemberName<TObj, TProp>(Expression<Func<TObj, TProp>> expression, string role)
    {
        var path = GetMemberPath(expression);
        if (path.Count == 1)
        {
            return path[0];
        }

        throw new NotSupportedException(
            $"{role} '{typeof(TObj).Name}.{string.Join(".", path)}' is a nested member path; only a property of "
            + $"'{typeof(TObj).Name}' itself is supported here. A nested member can be read by Select() from a source "
            + "entity. (TASK-843)");
    }

    /// <summary>
    /// TASK-843: the member path an expression reads off its parameter, from the parameter down: <c>r =&gt; r.Name</c>
    /// is <c>["Name"]</c>, <c>r =&gt; r.Sub.X</c> is <c>["Sub", "X"]</c>. The one producer of a view's source paths.
    /// A conversion around the whole path is looked through (a nullable lift or an enum cast), and so is a final
    /// <c>Nullable</c> <c>.Value</c> (<c>c =&gt; c.Guid!.Value</c> is <c>["Guid"]</c>). Refused, by name: a chain that
    /// does not start at the parameter (a captured variable), and a member read off something that is not a stored
    /// object (a string's <c>Length</c>, a collection's <c>Count</c>, a struct's member) - each of those, and a
    /// <c>.Value</c>, used to be recorded as its last name.
    /// </summary>
    private static IReadOnlyList<string> GetMemberPath<TObj, TProp>(Expression<Func<TObj, TProp>> expression)
    {
        var body = expression.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert)
        {
            body = convert.Operand;
        }

        var names = new List<string>();
        var current = body;
        while (current is MemberExpression member)
        {
            var owner = member.Expression?.Type;

            // A Nullable's Value is the value itself, as TASK-840's filter path reads it: c => c.Guid!.Value is Guid.
            // It used to be recorded as source field "Value".
            if (names.Count == 0 && owner != null && Nullable.GetUnderlyingType(owner) != null && member.Member.Name == "Value")
            {
                current = member.Expression;
                continue;
            }

            if (member.Expression is not ParameterExpression && owner != null && !IsStoredObject(owner))
            {
                throw new NotSupportedException(
                    $"'{expression}' reads '{member.Member.Name}' of {owner.Name}, which is not a stored member of "
                    + $"'{typeof(TObj).Name}'. Select a property, or a property path through nested objects. (TASK-843)");
            }

            names.Add(member.Member.Name);
            current = member.Expression;
        }

        if (names.Count == 0 || current is not ParameterExpression)
        {
            throw new ArgumentException(
                $"Expression must be a member access on its parameter ('{typeof(TObj).Name}'), such as x => x.Name or x => x.Sub.Name.",
                nameof(expression));
        }

        names.Reverse();
        return names.AsReadOnly();
    }

    /// <summary>An object whose properties are stored members: a class that is not a string or a collection.</summary>
    private static bool IsStoredObject(Type type)
        => type.IsClass && type != typeof(string) && !typeof(System.Collections.IEnumerable).IsAssignableFrom(type);
}
