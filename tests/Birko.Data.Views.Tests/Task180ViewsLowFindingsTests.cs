using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Data.Views;
namespace Birko.Data.Views.Tests;
/// <summary>TASK-180: low findings in Birko.Data.Views.</summary>
public class Task180ViewsLowFindingsTests
{
    public class Order { public decimal Total { get; set; } public decimal Net { get; set; } }
    public class Totals { public decimal Sum { get; set; } }

    [Fact] // SH-L364
    public void Two_aggregates_on_one_view_property_are_refused()
    {
        var act = () => new ViewDefinitionBuilder<Totals>().From<Order>()
            .Sum<Order, decimal>(o => o.Total, v => v.Sum).Sum<Order, decimal>(o => o.Net, v => v.Sum).Build();
        act.Should().Throw<InvalidOperationException>().WithMessage("*'Sum'*2 times*");
    }

    [Fact] // SH-L356, SH-L358: the shared paging guard
    public void Negative_paging_is_refused_by_name()
    {
        ((Action)(() => ViewPaging.Require(-1, null))).Should().Throw<ArgumentOutOfRangeException>().WithParameterName("limit");
        ((Action)(() => ViewPaging.Require(null, -1))).Should().Throw<ArgumentOutOfRangeException>().WithParameterName("offset");
        ((Action)(() => ViewPaging.Require(0, 0))).Should().NotThrow();
    }

    [Fact] // SH-L354: through the scan's one step that creates a mapping; a type with no parameterless constructor cannot be
    // put in this assembly, which other tests scan in parallel (rule 61).
    public void A_mapping_without_a_parameterless_constructor_is_named()
    {
        var invoke = typeof(ViewMapRegistry).GetMethod("Invoke", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        Func<object?> step = () => throw new MissingMethodException("no ctor");
        var act = () => invoke.Invoke(null, new object[] { typeof(Totals), "its constructor", step });
        act.Should().Throw<System.Reflection.TargetInvocationException>()
            .WithInnerException<InvalidOperationException>().WithMessage("*Totals*no public parameterless constructor*");
    }
}
