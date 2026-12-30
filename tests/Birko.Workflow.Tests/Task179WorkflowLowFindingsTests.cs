using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Workflow.Core; using Birko.Workflow.Definition; using Birko.Workflow.Execution; using Birko.Workflow.Extensions; using Birko.Workflow.Visualization;
using Microsoft.Extensions.DependencyInjection;
namespace Birko.Workflow.Tests;
/// <summary>TASK-179: low spec-harvest findings in Birko.Workflow (verdicts in SPEC-HARVEST-FINDINGS-2026-07-30.md).</summary>
public class Task179WorkflowLowFindingsTests
{
    public class Doc { public int N { get; set; } }

    private static WorkflowDefinition<Doc> Simple(Func<IWorkflowInstance<Doc>, bool>? guard = null)
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("Draft");
        b.State("Draft");
        b.State("Done").IsFinal();
        var t = b.Transition("go", "Draft", "Done");
        if (guard != null) t.Guard(guard, "nope");
        return b.Build();
    }

    [Fact] // SH-L367
    public async Task A_throwing_guard_is_named_and_leaves_the_instance_as_it_was()
    {
        var def = Simple(_ => throw new FormatException("bad guard"));
        var instance = WorkflowInstance<Doc>.Create(def, new Doc());
        var thrown = await ((Func<Task>)(() => new WorkflowEngine().FireAsync(def, instance, "go"))).Should().ThrowAsync<WorkflowGuardException>();
        thrown.Which.InnerException.Should().BeOfType<FormatException>();
        thrown.Which.Trigger.Should().Be("go");
        instance.Status.Should().Be(WorkflowStatus.Active);
        instance.CurrentState.Should().Be("Draft");
    }

    [Fact] // SH-L373
    public void A_builder_used_after_Build_does_not_change_the_definition()
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("Draft");
        var draft = b.State("Draft");
        b.State("Done").IsFinal();
        var go = b.Transition("go", "Draft", "Done");
        var def = b.Build();
        draft.OnEntry((_, _) => Task.CompletedTask);
        go.Guard(_ => false, "late");
        def.States.First(s => s.Name == "Draft").OnEntryActions.Should().BeEmpty();
        def.Transitions.Single().Guards.Should().BeEmpty();
    }

    [Fact] // SH-L374, SH-L375
    public void Blank_names_and_null_delegates_are_refused_where_they_are_given()
    {
        var b = new WorkflowBuilder<Doc>("w");
        ((Action)(() => b.InitialState(" "))).Should().Throw<ArgumentException>().WithParameterName("state");
        var t = b.State("A").And().Transition("go", "A", "A");
        ((Action)(() => t.Guard(null!))).Should().Throw<ArgumentNullException>().WithParameterName("predicate");
        ((Action)(() => t.Guard(_ => true, null!))).Should().Throw<ArgumentNullException>().WithParameterName("reason");
        ((Action)(() => t.Action(null!))).Should().Throw<ArgumentNullException>().WithParameterName("action");
        ((Action)(() => b.State("B").OnEntry(null!))).Should().Throw<ArgumentNullException>().WithParameterName("action");
    }

    [Fact] // SH-L376
    public async Task A_null_definition_or_trigger_is_refused_by_name()
    {
        var def = Simple();
        var instance = WorkflowInstance<Doc>.Create(def, new Doc());
        await ((Func<Task>)(() => new WorkflowEngine().FireAsync(null!, instance, "go"))).Should().ThrowAsync<ArgumentNullException>().WithParameterName("definition");
        await ((Func<Task>)(() => new WorkflowEngine().FireAsync(def, instance, null!))).Should().ThrowAsync<ArgumentNullException>().WithParameterName("trigger");
    }

    [Fact] // SH-L377
    public async Task A_transition_makes_a_NotStarted_instance_Active()
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("A");
        b.State("A"); b.State("B"); b.State("Done").IsFinal();
        b.Transition("next", "A", "B");
        var def = b.Build();
        var instance = WorkflowInstance<Doc>.Restore(Guid.NewGuid(), "A", WorkflowStatus.NotStarted, new Doc());
        await new WorkflowEngine().FireAsync(def, instance, "next");
        instance.Status.Should().Be(WorkflowStatus.Active);
    }

    [Fact] // SH-L378
    public void A_second_AddWorkflowEngine_replaces_the_first()
    {
        var services = new ServiceCollection();
        services.AddWorkflowEngine().AddWorkflowEngine(o => o.LockWaitTimeout = TimeSpan.FromSeconds(3));
        services.Count(d => d.ServiceType == typeof(IWorkflowEngine)).Should().Be(1);
        ((WorkflowEngine)services.BuildServiceProvider().GetRequiredService<IWorkflowEngine>()).LockWaitTimeout.Should().Be(TimeSpan.FromSeconds(3));
        ((Action)(() => services.AddWorkflowEngine(null!))).Should().Throw<ArgumentNullException>().WithParameterName("configure");
        // and the other order: the plain call replaces a configured one too
        var reversed = new ServiceCollection();
        reversed.AddWorkflowEngine(o => o.LockWaitTimeout = TimeSpan.FromSeconds(3)).AddWorkflowEngine();
        reversed.Count(d => d.ServiceType == typeof(IWorkflowEngine)).Should().Be(1);
        reversed.Count(d => d.ServiceType == typeof(IWorkflowDiagramGenerator)).Should().Be(1);
    }

    [Fact] // SH-L380, SH-L381
    public void Mermaid_keeps_states_apart_and_skips_blank_descriptions()
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("In Review");
        b.State("In Review").Description("  ");
        b.State("In_Review");
        b.State("Done: \"ok\"").IsFinal();
        b.Transition("a", "In Review", "In_Review");
        b.Transition("b", "In_Review", "Done: \"ok\"");
        var text = new MermaidDiagramGenerator().Generate(b.Build());
        text.Should().Contain("state \"In Review\" as s0").And.Contain("state \"In_Review\" as s1").And.Contain("state \"Done: #quot;ok#quot;\" as s2");
        text.Should().Contain("s0 --> s1 : a").And.Contain("s1 --> s2 : b");
        text.Should().NotMatchRegex(@"(?m)^\s+s0 :\s*$");
    }

    [Fact] // SH-L382
    public void Dot_escapes_backslashes_and_line_breaks()
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("back\\");
        b.State("back\\").Description("two\nlines");
        b.State("Done").IsFinal();
        b.Transition("go", "back\\", "Done");
        var text = new DotDiagramGenerator().Generate(b.Build());
        text.Should().Contain("\"back\\\\\"").And.Contain("back\\\\\\ntwo lines");
    }

    [Fact] // SH-L387
    public void A_transition_out_of_a_final_state_is_refused()
    {
        var b = new WorkflowBuilder<Doc>("w").InitialState("Draft");
        b.State("Draft"); b.State("Closed").IsFinal();
        b.Transition("close", "Draft", "Closed");
        b.Transition("reopen", "Closed", "Draft");
        ((Action)(() => b.Build())).Should().Throw<InvalidOperationException>().WithMessage("*reopen*final state 'Closed'*");
    }
}
