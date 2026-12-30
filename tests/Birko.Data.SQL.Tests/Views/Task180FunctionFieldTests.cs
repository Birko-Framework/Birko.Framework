using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using System.Reflection; using Birko.Data.SQL.Fields;
namespace Birko.Data.SQL.Tests.Views;
/// <summary>TASK-180, SH-L363: a function the producer does not build is refused; it returned null.</summary>
public class Task180FunctionFieldTests
{
    private sealed class Sample { public int Value { get; set; } }
    [Fact] public void An_unknown_aggregate_function_is_refused_by_name()
    {
        var prop = typeof(Sample).GetProperty(nameof(Sample.Value))!;
        ((Action)(() => FunctionField.CreateFunctionField(prop, "MEDIAN", new IntegerField(prop, "Value")))).Should().Throw<NotSupportedException>().WithMessage("*MEDIAN*");
    }
}
