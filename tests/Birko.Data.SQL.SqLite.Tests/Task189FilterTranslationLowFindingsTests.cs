using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.Expressions;
using Birko.Data.Filters;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Conditions;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-189: the low spec-harvest findings in <c>filter-expression-translation</c> fixed here. Verdicts for all 13 are in
/// SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task189FilterTranslationLowFindingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t189-{Guid.NewGuid():N}");

    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T189Rows")]
    public class Row : AbstractModel { public string? Name { get; set; } public int Age { get; set; } }

    private Data.SQL.Connectors.SqLiteConnector Connector()
    {
        var connector = (Data.SQL.Connectors.SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, "t.db")).GetConnector();
        connector.CreateTable(new[] { typeof(Row) });
        foreach (var (name, age) in new[] { ("a", 1), ("b", 2), ("c", 3) })
            connector.Insert(new Row { Guid = Guid.NewGuid(), Name = name, Age = age });
        return connector;
    }

    // ── SH-L134 ──

    [Fact]
    public void ModelsByGuid_refuses_null_instead_of_meaning_every_row()
    {
        ((Action)(() => new ModelsByGuid<Row>(null!))).Should().Throw<ArgumentNullException>();
        var filter = new ModelsByGuid<Row>(Array.Empty<Guid>());
        ((Action)(() => filter.Guids = null!)).Should().Throw<ArgumentNullException>();
        filter.Filter().Should().NotBeNull("an empty list is a filter that matches nothing, never no filter");
    }

    // ── SH-L136 ──

    private static int _sideEffects;
    private static bool SideEffect() { _sideEffects++; return true; }
    private static string Cancelled() => throw new OperationCanceledException();

    [Fact]
    public void A_constant_conditional_never_evaluates_its_discarded_branch()
    {
        var flag = true;
        _sideEffects = 0;
        Expression<Func<Row, bool>> filter = x => flag ? x.Name == "a" : SideEffect();

        var normalized = ExpressionNormalizer.Normalize(filter);

        _sideEffects.Should().Be(0);
        normalized!.ToString().Should().Contain("x.Name == \"a\"");
    }

    [Fact]
    public void Cancellation_inside_a_folded_subtree_propagates()
    {
        Expression<Func<Row, bool>> filter = x => x.Name == Cancelled();
        ((Action)(() => ExpressionNormalizer.Normalize(filter))).Should().Throw<OperationCanceledException>();
    }

    // ── SH-L137 ──

    [Fact]
    public void The_combinators_refuse_a_null_right_side_and_the_replacer_null_parameters()
    {
        Expression<Func<Row, bool>> left = x => x.Age > 1;
        ((Action)(() => ExpressionParameterReplacer.AndAlso(left, null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => ExpressionParameterReplacer.OrElse(left, null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new ExpressionParameterReplacer(null!, left.Parameters[0]))).Should().Throw<ArgumentNullException>();
    }

    // ── SH-L140 ──

    private sealed class CountingList : IEnumerable
    {
        public int Enumerations;
        private readonly object[] _items;
        public CountingList(params object[] items) => _items = items;
        public IEnumerator GetEnumerator() { Enumerations++; return _items.GetEnumerator(); }
    }

    [Fact]
    public void A_rules_IN_list_is_enumerated_once_and_still_matches()
    {
        var values = new CountingList("a", "c");
        var conditions = RuleConditionConverter.ToConditions<Row>(new Rule("Name", ComparisonOperator.In, values)).ToList();

        var rows = Connector().Select(typeof(Row), conditions).Cast<Row>().Select(r => r.Age).OrderBy(a => a).ToList();

        rows.Should().Equal(1, 3);
        values.Enumerations.Should().Be(1, "materialised once; the strategy's emptiness test and its rendering read the copy");
    }

    // ── SH-L142 ──

    [Fact]
    public void A_seeded_constant_key_is_not_overwritten_or_collided_with()
    {
        var parameters = new Dictionary<string, object> { ["@Const1"] = "seeded" };
        Expression<Func<Row, string>> value = x => "fresh";

        var sql = DataBase.ParseExpression(value.Body, parameters);

        parameters["@Const1"].Should().Be("seeded");
        parameters.Should().ContainKey(sql!).WhoseValue.Should().Be("fresh");
    }
}
