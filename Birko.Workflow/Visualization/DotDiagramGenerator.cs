using System.Text;
using Birko.Workflow.Core;

namespace Birko.Workflow.Visualization;

public sealed class DotDiagramGenerator : IWorkflowDiagramGenerator
{
    public string Generate<TData>(IWorkflowDefinition<TData> definition)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"digraph \"{Escape(definition.Name)}\" {{");
        sb.AppendLine("    rankdir=LR;");
        sb.AppendLine("    node [shape=rectangle, style=rounded];");
        sb.AppendLine();

        sb.AppendLine("    __start__ [shape=point, width=0.2];");
        sb.AppendLine($"    __start__ -> \"{Escape(definition.InitialState)}\";");
        sb.AppendLine();

        foreach (var state in definition.States)
        {
            // TASK-179, SH-L382: the parts are escaped before the line break between them is added, so the break stays a
            // DOT line break and nothing in a name or description becomes one.
            var label = !string.IsNullOrWhiteSpace(state.Description)
                ? $"{Escape(state.Name)}\\n{Escape(state.Description)}"
                : Escape(state.Name);

            var attrs = state.IsFinal
                ? $"[label=\"{label}\", shape=doublecircle]"
                : $"[label=\"{label}\"]";

            sb.AppendLine($"    \"{Escape(state.Name)}\" {attrs};");
        }

        sb.AppendLine();

        foreach (var transition in definition.Transitions)
        {
            sb.AppendLine($"    \"{Escape(transition.FromState)}\" -> \"{Escape(transition.ToState)}\" [label=\"{Escape(transition.Trigger)}\"];");
        }

        sb.AppendLine("}");

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// TASK-179, SH-L382: a backslash first, then a quote, and a line break collapsed to a space, as the Mermaid generator
    /// does. Only the quote was escaped, so a name ending in a backslash escaped the closing quote and left the DOT
    /// unterminated, and an embedded backslash-n became a Graphviz line break.
    /// </summary>
    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
}
