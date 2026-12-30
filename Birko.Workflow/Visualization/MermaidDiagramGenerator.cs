using System.Text;
using Birko.Workflow.Core;

namespace Birko.Workflow.Visualization;

public sealed class MermaidDiagramGenerator : IWorkflowDiagramGenerator
{
    public string Generate<TData>(IWorkflowDefinition<TData> definition)
    {
        // TASK-179, SH-L380: each state is a generated id (s0, s1, ...) labelled with its name, so any name renders as itself.
        // Names were the ids with spaces turned into underscores, so "In Review" and "In_Review" became one node, and a
        // name holding ':' or '-' broke the diagram.
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        string Id(string name)
        {
            if (!ids.TryGetValue(name, out var id)) ids[name] = id = "s" + ids.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return id;
        }
        var sb = new StringBuilder();
        sb.AppendLine("stateDiagram-v2");
        foreach (var state in definition.States)
        {
            sb.AppendLine($"    state \"{EscapeLabel(state.Name)}\" as {Id(state.Name)}");
        }
        sb.AppendLine($"    [*] --> {Id(definition.InitialState)}");
        foreach (var state in definition.States)
        {
            // SH-L381: a blank description is no description; it emitted "Draft : ", which Mermaid refuses.
            if (!string.IsNullOrWhiteSpace(state.Description))
            {
                sb.AppendLine($"    {Id(state.Name)} : {EscapeLabel(state.Description)}");
            }
        }
        foreach (var transition in definition.Transitions)
        {
            sb.AppendLine($"    {Id(transition.FromState)} --> {Id(transition.ToState)} : {EscapeLabel(transition.Trigger)}");
        }
        foreach (var state in definition.States.Where(s => s.IsFinal))
        {
            sb.AppendLine($"    {Id(state.Name)} --> [*]");
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>A label on one line, with a double quote as Mermaid's entity (it would close a quoted state label).</summary>
    private static string EscapeLabel(string value) =>
        EscapeDescription(value).Replace("\"", "#quot;");

    // State descriptions are free text on the `Name : Description` line, so (unlike state
    // names/triggers) spaces are legal and must be preserved — but a newline would break the
    // single-line diagram statement and produce invalid Mermaid. Collapse CR/LF to spaces and
    // trim so the description stays on one line (CR-L403).
    private static string EscapeDescription(string value) =>
        value.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
}
