using System.Globalization;

namespace Birko.AI.Tools
{
    /// <summary>
    /// TASK-1100 (the user's decision): a tool result is capped at <c>AgentOptions.MaxToolResultCharacters</c>, cut with a
    /// note that says it was cut and how to get the rest, because one unbounded result overflowed the model's context and
    /// failed the run (DraCode TASK-296). The tools that know how to page or narrow give a specific hint; the agent applies
    /// <see cref="Cap"/> to every result as the safety net, a custom tool's included. A capped result — its note included —
    /// is never longer than the cap, so the agent's safety net does not cut a tool's own note (TASK-1100's merge gate).
    /// </summary>
    public static class ToolOutput
    {
        /// <summary>
        /// The start of <paramref name="text"/> and a note, within <paramref name="max"/> characters in all, or the text
        /// unchanged when it fits (or <paramref name="max"/> is 0 or less: unlimited).
        /// </summary>
        public static string Cap(string text, int max, string howToGetMore = "Narrow the request to see the rest.")
        {
            if (max <= 0 || text.Length <= max) return text;
            var keep = Budget(max, Math.Min(max / 2, 120 + howToGetMore.Length));
            return text[..keep] + string.Create(CultureInfo.InvariantCulture,
                $"\n\n[Result cut: showing {keep:N0} of {text.Length:N0} characters. {howToGetMore}]");
        }

        /// <summary>
        /// The characters a tool can use for its body when its own note, up to <paramref name="noteReserve"/> characters,
        /// must fit within <paramref name="max"/> too. Unlimited when <paramref name="max"/> is 0 or less.
        /// </summary>
        public static int Budget(int max, int noteReserve = 240) => max <= 0 ? int.MaxValue : Math.Max(1, max - noteReserve);

        /// <summary>
        /// The start and the end of <paramref name="text"/> within <paramref name="max"/> characters, for output whose end
        /// matters most (a command's errors come last) and which cannot be fetched again without running it again.
        /// </summary>
        public static string CapHeadAndTail(string text, int max)
        {
            if (max <= 0 || text.Length <= max) return text;
            var room = Budget(max);
            var head = room / 3;
            var tail = room - head;
            return text[..head]
                + string.Create(CultureInfo.InvariantCulture,
                    $"\n\n[Output cut: {text.Length - room:N0} of {text.Length:N0} characters omitted from the middle; the start and the ")
                + "end are shown. Redirect the output to a file (run_command's command_line) and read it in pages to see all of it.]\n\n"
                + text[^tail..];
        }
    }
}
