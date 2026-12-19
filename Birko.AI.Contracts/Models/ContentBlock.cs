namespace Birko.AI.Models
{
    public class ContentBlock
    {
        public string? Type { get; set; }
        public string? Text { get; set; }

        // For tool use
        public string? Id { get; set; }
        public string? Name { get; set; }
        public Dictionary<string, object>? Input { get; set; }

        /// <summary>
        /// Set when a tool call's arguments did not parse as a JSON object (TASK-1107, from DraCode TASK-294): the parser's
        /// error. <see cref="Input"/> is then empty, so the call can still be sent back in the conversation, and the agent
        /// does not run the tool: it answers the call with an error asking for it again. Not part of any request.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string? InputError { get; set; }

        /// <summary>The arguments text that did not parse, cut to <see cref="RawInputMaxCharacters"/>; set with <see cref="InputError"/>.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string? RawInput { get; set; }

        /// <summary>How much of unparsable arguments <see cref="RawInput"/> keeps.</summary>
        public const int RawInputMaxCharacters = 2_000;

        /// <summary>
        /// A tool_use block from a call's arguments text (TASK-1107): empty or missing is no arguments; a JSON object is the
        /// input; anything else (broken JSON, or JSON that is not an object) is an unparsed call, with
        /// <see cref="InputError"/> and <see cref="RawInput"/> set and an empty <see cref="Input"/>. Every provider builds
        /// its tool calls through this, so a broken call never fails the reply and never runs the tool with made-up input.
        /// </summary>
        public static ContentBlock ToolUse(string? id, string? name, string? argumentsJson)
        {
            var block = new ContentBlock { Type = "tool_use", Id = id, Name = name, Input = new Dictionary<string, object>() };
            if (string.IsNullOrWhiteSpace(argumentsJson)) return block;
            try
            {
                var input = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(argumentsJson);
                if (input is null) return Unparsed(block, "the arguments are null, not a JSON object", argumentsJson); // review
                block.Input = input;
            }
            // An escaped lone surrogate ('\ud800') is invalid text: ArgumentException / InvalidOperationException (review).
            catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException or InvalidOperationException)
            {
                return Unparsed(block, ex.Message, argumentsJson);
            }
            return block;
        }

        /// <summary>
        /// A tool_use block from a call's <c>arguments</c> as the reply carried it (TASK-1107's review): a string is the
        /// arguments text, an object is used as written (some servers send one), missing or null is no arguments, and any
        /// other kind (a number, an array) is an unparsed call.
        /// </summary>
        public static ContentBlock ToolUse(string? id, string? name, System.Text.Json.JsonElement? arguments)
            => arguments?.ValueKind switch
            {
                null or System.Text.Json.JsonValueKind.Undefined or System.Text.Json.JsonValueKind.Null => ToolUse(id, name, (string?)null),
                System.Text.Json.JsonValueKind.String => ToolUse(id, name, StringOrRaw(arguments.Value)),
                System.Text.Json.JsonValueKind.Object => ToolUse(id, name, arguments.Value.GetRawText()),
                _ => Unparsed(new ContentBlock { Type = "tool_use", Id = id, Name = name, Input = new Dictionary<string, object>() },
                    $"the arguments are a JSON {arguments.Value.ValueKind}, not an object", arguments.Value.GetRawText()),
            };

        // A string value's text; its raw JSON when it is not valid text (a lone surrogate), so the parse marks the call.
        private static string StringOrRaw(System.Text.Json.JsonElement value)
        {
            try { return value.GetString() ?? ""; }
            catch (InvalidOperationException) { return value.GetRawText(); }
        }

        private static ContentBlock Unparsed(ContentBlock block, string error, string raw)
        {
            block.Input = new Dictionary<string, object>();
            block.InputError = error;
            block.RawInput = raw.Length > RawInputMaxCharacters ? raw[..RawInputMaxCharacters] + "…" : raw;
            return block;
        }
    }
}
