using System;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-1172 (the user's decision): a refusal message keeps the filter's shape and blanks its values, so a literal never reaches a log or an error response.</summary>
public class Task1172RedactedRefusalTests
{
    public class Row : AbstractModel { public string? Name { get; set; } public int Amount { get; set; } }
    private static readonly int[] Ids = { 1, 2 };

    [Fact]
    public void An_untranslatable_operand_is_refused_without_its_literal()
    {
        var act = () => Birko.Data.SQL.DataBase
            .ParseConditionExpression((Expression<Func<Row, bool>>)(x => Ids.Contains(x.Name!.IndexOf("zz-secret-literal"))))
            .ToList();

        var e = act.Should().Throw<NotSupportedException>().Which;
        e.Message.Should().Contain("Cannot translate operand").And.NotContain("zz-secret-literal").And.Contain("<value>");
    }
}
