using Birko.Workflow.Definition;
using Birko.Workflow.Visualization;
using FluentAssertions;
using Xunit;

namespace Birko.Workflow.Tests;

public class VisualizationTests
{
    private static WorkflowDefinition<string> CreateSimpleWorkflow()
    {
        return new WorkflowBuilder<string>("TestFlow")
            .InitialState("A")
            .State("A").Description("Start").And()
            .State("B").And()
            .State("C").IsFinal().And()
            .Transition("go", "A", "B").And()
            .Transition("finish", "B", "C").And()
            .Build();
    }

    [Fact]
    public void MermaidGenerator_ProducesValidOutput()
    {
        var generator = new MermaidDiagramGenerator();
        var output = generator.Generate(CreateSimpleWorkflow());

        output.Should().Contain("stateDiagram-v2");
        // TASK-179 (SH-L380): states are generated ids labelled with their names, so a name never has to be an identifier.
        output.Should().Contain("state \"A\" as s0").And.Contain("state \"B\" as s1").And.Contain("state \"C\" as s2");
        output.Should().Contain("[*] --> s0");
        output.Should().Contain("s0 : Start");
        output.Should().Contain("s0 --> s1 : go");
        output.Should().Contain("s1 --> s2 : finish");
        output.Should().Contain("s2 --> [*]");
    }

    [Fact]
    public void MermaidGenerator_DescriptionWithNewline_StaysSingleLine()
    {
        // CR-L403: a state description is free text on the `Name : Description` line. A newline
        // in it would split the single-line diagram statement and produce invalid Mermaid, so
        // CR/LF are collapsed to spaces (state names/triggers still go through the name escape).
        var workflow = new WorkflowBuilder<string>("DescFlow")
            .InitialState("A")
            .State("A").Description("Line one\r\nLine two\nLine three").And()
            .State("B").IsFinal().And()
            .Transition("go", "A", "B").And()
            .Build();

        var generator = new MermaidDiagramGenerator();
        var output = generator.Generate(workflow);

        output.Should().Contain("s0 : Line one Line two Line three"); // TASK-179: state A is the id s0
        // The description line must not introduce a raw newline into the statement.
        output.Should().NotContain("Line one\r");
        output.Should().NotContain("Line one\n");
    }

    [Fact]
    public void DotGenerator_ProducesValidOutput()
    {
        var generator = new DotDiagramGenerator();
        var output = generator.Generate(CreateSimpleWorkflow());

        output.Should().Contain("digraph \"TestFlow\"");
        output.Should().Contain("rankdir=LR");
        output.Should().Contain("__start__");
        output.Should().Contain("__start__ -> \"A\"");
        output.Should().Contain("\"A\" -> \"B\" [label=\"go\"]");
        output.Should().Contain("\"B\" -> \"C\" [label=\"finish\"]");
        output.Should().Contain("doublecircle");
    }
}
