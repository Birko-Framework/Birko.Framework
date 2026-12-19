using System.Collections.Generic;
using System.Linq;

namespace Birko.AI.Models
{
    /// <summary>
    /// What of a growing conversation is sent to the model, within a size budget (TASK-1105, from DraCode TASK-296; the
    /// user's decisions). One window per run: it remembers where it cut, so the copy it sends starts at the same turn for
    /// several calls and the provider's prompt cache keeps matching.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Over <see cref="MaxCharacters"/>, it cuts the copy down to three quarters of the budget: the first user message as it
    /// is, then one plain-text user message, the note, saying how many earlier messages were left out, then a tail that
    /// starts at an assistant turn (<see cref="ConversationTrimmer"/>'s rule: a tool_result is never sent without its
    /// tool_use). The note is a message of its own, so the first message goes out untouched whatever its shape, and every
    /// provider can send a string (two user turns in a row: TASK-546 measured every provider accepts or merges them).
    /// </para>
    /// <para>
    /// The text a left-out user turn carries is not lost: its text blocks, whatever the turn's shape (beside tool results
    /// or an image too), go into the note, in order (the user's decision, raised by DraCode: a person's answer, an
    /// escalation's resolution or a "the specification changed" note arrives mid-run as a user turn). The note carries at
    /// most a quarter of the budget, newest first, the one that does not fit cut to what is left, and counts any older
    /// ones it could not carry. A tool result's own content and assistant turns are what is cut. The conversation itself is
    /// never changed.
    /// </para>
    /// <para>
    /// A message's size is its checkpoint JSON (<see cref="ConversationCheckpoint"/>), the note's included: text, tool calls
    /// with their input, and tool results alike. When no cut brings the copy within the budget, the cut that sends the
    /// least is taken and <see cref="OverBudget"/> says so; messages before the first user turn are always sent and counted;
    /// a provider that refuses the copy answers <see cref="LlmFailureKind.ContextWindowExceeded"/>.
    /// </para>
    /// </remarks>
    public sealed class ConversationWindow
    {
        private int _start;

        // Each message's size and user text, by index, measured once per run (TASK-1105's sixth review: every call
        // re-serialized the whole conversation, images included). Within a run the conversation only grows, so an index
        // keeps its message. An entry is measured again, with everything after it, when its message or its Content was
        // replaced (a hook that compacts a turn assigns new Content; ninth review). A change made inside the same Content
        // object (an item of its list edited in place) is not seen.
        private readonly List<(Message Message, object? Content, int Size, string? Text)> _measured = new();

        /// <param name="maxCharacters">The budget; 0 or less sends every message.</param>
        public ConversationWindow(int maxCharacters) => MaxCharacters = maxCharacters;

        public int MaxCharacters { get; }

        /// <summary>How many messages the last <see cref="Prepare"/> left out.</summary>
        public int LeftOut { get; private set; }

        /// <summary>Whether the last <see cref="Prepare"/> sent more than the budget, because no cut could bring it within.</summary>
        public bool OverBudget { get; private set; }

        /// <summary>
        /// The note sent after the first user message when <paramref name="leftOut"/> messages were left out, carrying the
        /// text of the left-out user turns, <paramref name="keptTexts"/>, in order.
        /// </summary>
        public static string Note(int leftOut, IReadOnlyList<string>? keptTexts = null)
        {
            var note = $"[{leftOut} earlier message(s) of this conversation were left out to stay within its size budget.]";
            if (keptTexts is not { Count: > 0 }) return note;
            return note + "\n[Messages from the user among them, in order:]\n" + string.Join("\n---\n", keptTexts);
        }

        /// <returns>The messages to send: <paramref name="conversation"/> itself when it fits or the budget is off, else a new list.</returns>
        public List<Message> Prepare(List<Message> conversation)
        {
            System.ArgumentNullException.ThrowIfNull(conversation);
            LeftOut = 0;
            OverBudget = false;
            if (MaxCharacters <= 0) return conversation;

            var first = -1;
            for (var i = 0; i < conversation.Count; i++)
                if (conversation[i].Role == "user") { first = i; break; }
            if (first < 0) return conversation;

            for (var i = 0; i < conversation.Count; i++)
            {
                if (i < _measured.Count && ReferenceEquals(_measured[i].Message, conversation[i])
                    && ReferenceEquals(_measured[i].Content, conversation[i].Content)) continue;
                if (i < _measured.Count) _measured.RemoveRange(i, _measured.Count - i);
                _measured.Add((conversation[i], conversation[i].Content, Size(conversation[i]), null));
            }
            if (_measured.Count > conversation.Count) _measured.RemoveRange(conversation.Count, _measured.Count - conversation.Count);
            // suffix[i]: the size of messages i.. to the end, summed once per call.
            var suffix = new long[conversation.Count + 1];
            for (var i = conversation.Count - 1; i >= 0; i--) suffix[i] = suffix[i + 1] + _measured[i].Size;

            // The text a person or the host wrote in a user turn, whatever its shape (a tool result's own content is not),
            // read only when a note needs it, and once.
            string UserTextAt(int i)
            {
                var entry = _measured[i];
                if (entry.Text is null)
                {
                    entry.Text = entry.Message.Role == "user" ? UserText(entry.Message.Content) : "";
                    _measured[i] = entry;
                }
                return entry.Text;
            }
            // The note carries at most a quarter of the budget, so it cannot grow past what the budget can send.
            var carryBudget = MaxCharacters / 4;

            string NoteFor(int start)
            {
                var leftOut = start - first - 1;
                var carried = new List<string>();
                var carriedSize = 0L;
                var notCarried = 0;
                // Newest first: the one that does not fit whole is carried cut to what is left; only older ones are left
                // out, and counted.
                for (var i = first + leftOut; i > first; i--)
                {
                    var text = UserTextAt(i);
                    if (text.Length == 0) continue;
                    var room = carryBudget - carriedSize;
                    if (room <= 0) { notCarried++; continue; }
                    if (text.Length > room)
                    {
                        // Never between the halves of a surrogate pair (an emoji): a lone half is invalid JSON to some
                        // providers (tenth review).
                        var cutAt = (int)room;
                        if (cutAt > 0 && char.IsHighSurrogate(text[cutAt - 1])) cutAt--;
                        text = text[..cutAt] + " …[cut]";
                    }
                    carried.Insert(0, text);
                    carriedSize += text.Length;
                }
                var note = Note(leftOut, carried);
                if (notCarried > 0) note += $"\n[{notCarried} older message(s) from the user among them did not fit and were left out too.]";
                return note;
            }

            // What is sent from a start: the first message, the note (measured as the message it is) and the tail.
            // Messages before the first user turn (a resumed conversation may start with one) are sent and counted too
            // (review: they were sent uncounted, then dropped uncounted at the first cut).
            long Sent(int start) => start <= first + 1
                ? suffix[0]
                : suffix[0] - suffix[first + 1] + Size(NoteMessage(NoteFor(start))) + suffix[start];

            if (_start <= first + 1 || _start > conversation.Count) _start = first + 1;
            if (Sent(_start) > MaxCharacters)
            {
                var target = (long)MaxCharacters * 3 / 4;
                int? withinTarget = null, withinBudget = null, smallest = null;
                var smallestSize = long.MaxValue;
                for (var i = _start + 1; i < conversation.Count; i++)
                {
                    if (conversation[i].Role != "assistant") continue;
                    var size = Sent(i);
                    if (size < smallestSize) { smallestSize = size; smallest = i; }
                    if (withinBudget is null && size <= MaxCharacters) withinBudget = i;
                    if (size <= target) { withinTarget = i; break; }
                }
                // The earliest assistant turn that brings the copy within three quarters of the budget, else within the
                // budget, else the one that sends the least (the note grows as more is left out, so that is not always the
                // last; review). In that last case the copy is over the budget and OverBudget says so; the cut may then
                // move with every call, so the cache cannot hold, but that state is already failing and is reported rather
                // than hidden (TASK-1105's fifth review, the decision taken).
                if ((withinTarget ?? withinBudget ?? smallest) is { } start) _start = start;
            }

            OverBudget = Sent(_start) > MaxCharacters;
            if (_start <= first + 1) return conversation;
            LeftOut = _start - first - 1;
            var sent = conversation.Take(first + 1).ToList();
            sent.Add(NoteMessage(NoteFor(_start)));
            sent.AddRange(conversation.Skip(_start));
            return sent;
        }

        private static Message NoteMessage(string note) => new() { Role = "user", Content = note };

        // Measuring never ends a run, whatever the content holds (a cycle, an unsupported member, a null block; reviews):
        // what cannot be written as JSON is counted by its text.
        private static int Size(Message message)
        {
            try { return ConversationCheckpoint.MeasuredLength(message); }
            catch (System.Exception)
            {
                try { return message.GetText().Length; }
                catch (System.Exception) { return 0; }
            }
        }

        // The text blocks of a user turn, never a tool result's own content or an image's data: "" when it has none. Read
        // from the content's checkpoint JSON, the one form every shape has (a string, a block, a block list, the agent's
        // anonymous tool_result objects with text beside them, content restored as JSON): matching CLR shapes one by one
        // missed a new one in each review.
        private static string UserText(object? content)
        {
            System.Text.Json.Nodes.JsonNode? node;
            try { node = ConversationCheckpoint.ContentNode(content); }
            catch (System.Exception) { return ""; } // as Size: reading a note's text never ends a run
            return node switch
            {
                System.Text.Json.Nodes.JsonValue value when value.TryGetValue<string>(out var s) => s,
                System.Text.Json.Nodes.JsonArray array => string.Join("\n", array.Select(TextOfBlock).Where(t => t.Length > 0)),
                System.Text.Json.Nodes.JsonObject block => TextOfBlock(block),
                _ => "",
            };
        }

        private static string TextOfBlock(System.Text.Json.Nodes.JsonNode? block)
            => block is System.Text.Json.Nodes.JsonObject o && o["type"]?.GetValueKind() == System.Text.Json.JsonValueKind.String
                && (string?)o["type"] == "text" && o["text"]?.GetValueKind() == System.Text.Json.JsonValueKind.String
                ? (string?)o["text"] ?? ""
                : "";
    }
}
