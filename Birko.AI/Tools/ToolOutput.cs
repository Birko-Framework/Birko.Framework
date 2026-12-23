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
        /// <remarks>
        /// TASK-1126: the result, note included, never exceeds <paramref name="max"/>. The reserve was at most half the cap,
        /// shorter than the note below about 250 characters, so a small cap returned more than it allowed. Now the kept text
        /// shrinks until it fits; below the full note a short one is used, and below that only the text, cut. TASK-1127: a
        /// cut never splits a surrogate pair (an emoji), which left a lone half, invalid in the JSON the result travels in.
        /// </remarks>
        public static string Cap(string text, int max, string howToGetMore = "Narrow the request to see the rest.")
        {
            if (max <= 0 || text.Length <= max) return text;
            var keep = Budget(max, Math.Min(max / 2, 120 + howToGetMore.Length));
            var note = CutNote(keep, text.Length, howToGetMore);
            if (keep + note.Length > max)
            {
                keep = max - note.Length;
                note = CutNote(keep, text.Length, howToGetMore); // fewer digits: never longer than before
            }
            if (keep < 1)
            {
                note = ShortNote;
                keep = max - note.Length;
                if (keep < 1) return text[..StartLength(text, max)];
            }
            keep = StartLength(text, keep);
            return text[..keep] + CutNote(keep, text.Length, howToGetMore, note == ShortNote);
        }

        /// <summary>The note a cap puts after the text it kept.</summary>
        private static string CutNote(int keep, int length, string howToGetMore, bool shortForm = false)
            => shortForm ? ShortNote : string.Create(CultureInfo.InvariantCulture,
                $"\n\n[Result cut: showing {keep:N0} of {length:N0} characters. {howToGetMore}]");

        /// <summary>The note when the full one does not fit the cap (TASK-1126).</summary>
        private const string ShortNote = "\n[cut]";

        /// <summary>The marker between start and end when the full note does not fit the cap (TASK-1126).</summary>
        private const string ShortMarker = "\n[…]\n";

        /// <summary>At most <paramref name="length"/> characters from the start, not ending inside a surrogate pair (TASK-1127).</summary>
        private static int StartLength(string text, int length)
            => length > 0 && length < text.Length && char.IsHighSurrogate(text[length - 1]) ? length - 1 : length;

        /// <summary>At most <paramref name="length"/> characters from the end, not starting inside a surrogate pair (TASK-1127).</summary>
        private static int EndLength(string text, int length)
            => length > 0 && length < text.Length && char.IsLowSurrogate(text[text.Length - length]) ? length - 1 : length;

        /// <summary>
        /// The characters a tool can use for its body when its own note, up to <paramref name="noteReserve"/> characters,
        /// must fit within <paramref name="max"/> too. Unlimited when <paramref name="max"/> is 0 or less.
        /// </summary>
        public static int Budget(int max, int noteReserve = 240) => max <= 0 ? int.MaxValue : Math.Max(1, max - noteReserve);

        /// <summary>
        /// The start and the end of <paramref name="text"/> within <paramref name="max"/> characters, for output whose end
        /// matters most (a command's errors come last) and which cannot be fetched again without running it again.
        /// </summary>
        /// <remarks>
        /// TASK-1126: within <paramref name="max"/> at any size: the note reserve was a fixed 240, so a small cap returned a
        /// character and a 250-character note. Below the full note a short marker separates start and end, and below that
        /// only the end is kept. TASK-1127: neither cut splits a surrogate pair.
        /// </remarks>
        public static string CapHeadAndTail(string text, int max)
        {
            if (max <= 0 || text.Length <= max) return text;
            var room = Budget(max);
            var note = MiddleNote(text.Length - room, text.Length);
            if (room + note.Length > max)
            {
                room = max - note.Length;
                note = MiddleNote(text.Length - room, text.Length);
            }
            if (room < 2)
            {
                note = ShortMarker;
                room = max - note.Length;
                if (room < 2) return text[^EndLength(text, max)..];
            }
            var head = StartLength(text, room / 3);
            var tail = EndLength(text, room - room / 3);
            if (note != ShortMarker) note = MiddleNote(text.Length - head - tail, text.Length);
            return text[..head] + note + text[^tail..];
        }

        /// <summary>The note between the start and the end <see cref="CapHeadAndTail"/> keeps.</summary>
        private static string MiddleNote(int omitted, int length)
            => string.Create(CultureInfo.InvariantCulture,
                    $"\n\n[Output cut: {omitted:N0} of {length:N0} characters omitted from the middle; the start and the ")
                + "end are shown. Redirect the output to a file (run_command's command_line) and read it in pages to see all of it.]\n\n";
    }
}
