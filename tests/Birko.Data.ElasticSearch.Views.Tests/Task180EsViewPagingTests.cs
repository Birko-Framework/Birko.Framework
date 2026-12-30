#pragma warning disable CS0618
using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Data.Views; using Nest;
namespace Birko.Data.ElasticSearch.Views.Tests;
/// <summary>TASK-180: SH-L355, L356 — refused before any request, so no server is needed.</summary>
public class Task180EsViewPagingTests
{
    private class V { public string? Category { get; set; } }
    private static ViewDefinition Def() => new(name: "v", queryMode: ViewQueryMode.OnTheFly, primarySource: typeof(V), viewType: typeof(V),
        fields: new List<FieldSelector>(), joins: new List<JoinClause>(), aggregates: new List<AggregateClause>(),
        groupBy: new List<GroupByClause>(), hints: new Dictionary<string, object>());
    private static ElasticSearchViewStore<V> Store() => new(new ElasticClient(new ConnectionSettings(new Uri("http://127.0.0.1:1"))), Def());

    [Fact] public async Task A_negative_offset_is_refused_by_name()
        => await ((Func<Task>)(() => Store().QueryAsync(offset: -5))).Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("offset");

    [Fact] public async Task A_page_past_the_result_window_is_refused_rather_than_read_as_the_end()
        => await ((Func<Task>)(() => Store().QueryAsync(offset: 10000))).Should().ThrowAsync<InvalidOperationException>().WithMessage("*max_result_window*");
}
