using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Data.RavenDB.Views; using Birko.Data.Stores; using Birko.Data.Views;
namespace Birko.Data.RavenDB.Views.Tests;
/// <summary>TASK-180: SH-L360, L361. The builder never produces these shapes, so the definitions are built directly (the
/// constructor is internal; the shared project compiles into this assembly). The translator refuses them (rule 53).</summary>
public class Task180RavenTranslatorTests
{
    public class Sale { public string Region { get; set; } = ""; public decimal Total { get; set; } }
    public class V { public string Region { get; set; } = ""; public decimal Sum { get; set; } }
    private static ViewDefinition Def(List<FieldSelector> fields, List<AggregateClause> aggs, List<GroupByClause> groups) => new(
        name: "v", queryMode: ViewQueryMode.Persistent, primarySource: typeof(Sale), viewType: typeof(V), fields: fields,
        joins: new List<JoinClause>(), aggregates: aggs, groupBy: groups, hints: new Dictionary<string, object>());

    [Fact] public void A_group_key_nobody_selects_is_refused()
    {
        var def = Def(new List<FieldSelector>(), new List<AggregateClause> { new(AggregateFunction.Sum, typeof(Sale), "Total", "Sum") },
            new List<GroupByClause> { new(typeof(Sale), "Region") });
        ((Action)(() => RavenViewTranslator.TranslateToMapReduce(def))).Should().Throw<InvalidOperationException>().WithMessage("*Region*not selected*");
    }

    [Fact] public void A_sum_with_no_source_is_refused()
    {
        var def = Def(new List<FieldSelector>(), new List<AggregateClause> { new(AggregateFunction.Sum, typeof(Sale), null, "Sum") }, new List<GroupByClause>());
        ((Action)(() => RavenViewTranslator.TranslateToMapReduce(def))).Should().Throw<InvalidOperationException>().WithMessage("*Sum*no source*");
    }
}
