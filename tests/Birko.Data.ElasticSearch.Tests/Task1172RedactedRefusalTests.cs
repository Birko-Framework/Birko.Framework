using System;
using System.Linq.Expressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.ElasticSearch.Tests;

/// <summary>TASK-1172 (the user's decision): a refusal message keeps the filter's shape and blanks its values, so a literal never reaches a log or an error response.</summary>
public class Task1172RedactedRefusalTests
{
    public class M : Birko.Data.Models.AbstractModel { public string Name { get; set; } = ""; public int Count { get; set; } public int Other { get; set; } }

    private static string AllMessages(Exception e) { var s = ""; for (Exception? x = e; x != null; x = x.InnerException) s += x.Message + "\n"; return s; }

    [Fact]
    public void An_untranslatable_filter_is_refused_without_its_literal()
    {
        Expression<Func<M, bool>> filter = x => x.Count > x.Other && x.Name.Trim() == "zz-secret-literal";

        var act = () => Birko.Data.ElasticSearch.ElasticSearch.ParseFilterQuery(filter);

        var e = act.Should().Throw<NotSupportedException>().Which;
        AllMessages(e).Should().NotContain("zz-secret-literal");
        e.Message.Should().Contain("x.Name.Trim()").And.Contain("<value>");
    }
}
