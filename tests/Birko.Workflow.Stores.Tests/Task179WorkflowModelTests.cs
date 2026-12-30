using System; using System.Collections.Generic; using System.Linq; using FluentAssertions; using Xunit;
using Birko.Workflow.Core; using Birko.Workflow.Definition; using Birko.Workflow.Execution; using Birko.Workflow.Stores.Models;
namespace Birko.Workflow.Stores.Tests;
/// <summary>TASK-179: SH-L370, L371, L385 on the one workflow instance model.</summary>
public class Task179WorkflowModelTests
{
    public class Doc { public int N { get; set; } }
    private static WorkflowInstanceModel Row(string history = "[]", string state = "Draft", int status = 1) => new()
    {
        Guid = Guid.NewGuid(), WorkflowName = "w", CurrentState = state, Status = status, DataJson = "{\"n\":1}", HistoryJson = history,
    };

    [Fact] public void An_empty_history_is_no_history() => Row(history: "").ToInstance<Doc>().History.Should().BeEmpty(); // SH-L370

    [Fact] public void An_undefined_status_or_an_empty_state_is_refused_by_name() // SH-L371
    {
        ((Action)(() => Row(status: 99).ToInstance<Doc>())).Should().Throw<InvalidOperationException>().WithMessage("*status 99*");
        ((Action)(() => Row(state: "").ToInstance<Doc>())).Should().Throw<InvalidOperationException>().WithMessage("*no CurrentState*");
    }

    [Fact] public void An_instance_without_data_is_refused_by_name_on_save() // SH-L385
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("Draft");
        b.State("Draft"); b.State("Done").IsFinal(); b.Transition("go", "Draft", "Done");
        var instance = WorkflowInstance<Doc>.Create(b.Build(), null!);
        ((Action)(() => WorkflowInstanceModel.FromInstance("w", instance))).Should().Throw<InvalidOperationException>().WithMessage("*has no Data*");
        ((Action)(() => Row().UpdateFromInstance(instance))).Should().Throw<InvalidOperationException>().WithMessage("*has no Data*");
    }
}
