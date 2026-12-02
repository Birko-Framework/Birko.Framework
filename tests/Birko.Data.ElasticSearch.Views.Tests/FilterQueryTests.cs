// TASK-1036: these tests index documents straight into the unprefixed index, the case the settings-less
// ElasticSearchViewStore constructor still serves, so its obsoletion warning is expected here.
#pragma warning disable CS0618
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using Birko.Data.ElasticSearch.Views;
using Birko.Data.Views;
using FluentAssertions;
using Nest;
using Xunit;

namespace Birko.Data.ElasticSearch.Views.Tests;

/// <summary>
/// Regression for CR-H047: a supplied filter that the parser can't translate (ParseExpression
/// returns null, or throws) used to fall back to MatchAll — silently returning the whole dataset
/// (a landmine for count / existence / permission checks). It now throws NotSupportedException;
/// only a null filter maps to MatchAll.
/// </summary>
public class FilterQueryTests
{
    private class ReviewView
    {
        public string? Category { get; set; }
    }

    private static ViewDefinition MinimalDefinition() => new(
        name: "v",
        queryMode: ViewQueryMode.OnTheFly,
        primarySource: typeof(ReviewView),
        viewType: typeof(ReviewView),
        fields: new List<FieldSelector>(),
        joins: new List<JoinClause>(),
        aggregates: new List<AggregateClause>(),
        groupBy: new List<GroupByClause>(),
        hints: new Dictionary<string, object>());

    private static object? BuildFilter(Expression<Func<ReviewView, bool>>? filter)
    {
        var store = new ElasticSearchViewStore<ReviewView>(new ElasticClient(), MinimalDefinition());
        var method = typeof(ElasticSearchViewStore<ReviewView>)
            .GetMethod("BuildFilterQuery", BindingFlags.NonPublic | BindingFlags.Instance)!;
        try
        {
            return method.Invoke(store, new object?[] { filter });
        }
        catch (TargetInvocationException tie)
        {
            throw tie.InnerException!;
        }
    }

    [Fact]
    public void NullFilter_YieldsMatchAll()
    {
        var query = BuildFilter(null);

        query.Should().NotBeNull();
        query.Should().BeAssignableTo<QueryContainer>();
    }

    [Fact]
    public void SupportedFilter_Translates()
    {
        var act = () => BuildFilter(v => v.Category == "books");

        act.Should().NotThrow("a simple binary comparison is translatable");
    }

    [Fact]
    public void UntranslatableFilter_Throws_DoesNotWidenToMatchAll()
    {
        // `Trim()` is not in ParseMethodCall's supported set and is parameter-dependent, so it cannot be
        // constant-folded either — ParseExpression returns null. Verified against the parser, not assumed.
        //
        // This used to use a boolean ternary, on the stated premise that "a conditional body is not a
        // supported node type". That went stale when STORY-047 added the shared ExpressionNormalizer, which
        // desugars `c ? t : f` into (c && t) || (!c && f) — so the example became translatable, no exception
        // was thrown, and this test sat RED (TASK-267). `.Length` is not a valid substitute either: it
        // resolves too. The parser-level premise is now pinned by
        // Birko.Data.ElasticSearch.Tests.FilterQueryGuardTests.Untranslatable_IsStillNullFromTheRawParser,
        // so if `Trim()` ever becomes translatable this stops silently passing for the wrong reason.
        var act = () => BuildFilter(v => v.Category!.Trim() == "a");

        act.Should().Throw<NotSupportedException>("CR-H047: an untranslatable filter must not silently match everything");
    }
}
