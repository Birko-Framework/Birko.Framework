using Birko.Helpers;

namespace Birko.AI.Tools
{
    public class EditFileTool : Tool
    {
        public override string Name => "edit_file";
        public override string Description => "Edit a file by replacing a specific text block. Read the file first to see actual content.";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                file_path = new { type = "string", description = "Path to the file relative to workspace root" },
                old_text = new { type = "string", description = "The exact text to find and replace" },
                new_text = new { type = "string", description = "The replacement text" }
            },
            required = new[] { "file_path", "old_text", "new_text" }
        };

        public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var filePath = input["file_path"].ToString();
                var oldText = input["old_text"].ToString() ?? string.Empty;
                var newText = input["new_text"].ToString() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(filePath))
                    throw new ArgumentException("file_path is required");
                if (string.IsNullOrEmpty(oldText))
                    throw new ArgumentException("old_text is required");

                var (root, fullPath) = WorkspacePath.Resolve(workingDirectory, filePath.Trim(), Options?.AllowedExternalPaths);

                if (!PathHelper.IsPathSafe(fullPath, root, Options?.AllowedExternalPaths))
                    return Task.FromResult("Error: Access denied. Path must be in workspace or an allowed external path.");

                if (!File.Exists(fullPath))
                    return Task.FromResult($"Error: File does not exist: {filePath}");

                var content = File.ReadAllText(fullPath);

                var note = "";
                if (!content.Contains(oldText, StringComparison.Ordinal))
                {
                    // TASK-1103 (the user's decision): an old_text that differs only in line endings (a model writes \n, a
                    // Windows file holds \r\n) is unambiguous, so it is applied in the file's own line ending.
                    var ending = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                    var adjustedOld = WithLineEnding(oldText, ending);
                    if (adjustedOld == oldText || !content.Contains(adjustedOld, StringComparison.Ordinal))
                        return Task.FromResult(MissReply(filePath, content, oldText, Options?.MaxToolResultCharacters ?? 0));
                    oldText = adjustedOld;
                    newText = WithLineEnding(newText, ending);
                    note = $" (old_text matched once its line endings were read as the file's {(ending == "\r\n" ? "CRLF" : "LF")})";
                }

                var occurrences = CountOccurrences(content, oldText);
                if (occurrences > 1)
                    return Task.FromResult($"Error: old_text appears {occurrences} times. Provide a more specific text block.");

                var newContent = content.Replace(oldText, newText, StringComparison.Ordinal);
                File.WriteAllText(fullPath, newContent);
                return Task.FromResult("OK" + note);
            }
            catch (Exception ex)
            {
                return Task.FromResult($"Error: editing file failed: {ex.Message}");
            }
        }

        private static string WithLineEnding(string text, string ending)
            => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", ending, StringComparison.Ordinal);

        /// <summary>
        /// TASK-1103: a miss answered with up to 8,000 characters of the file's head on every attempt, so on a long session
        /// the misses alone filled the context, and the head was rarely where the text was. It now answers with the lines
        /// that look most like old_text, numbered, with a few lines around them, within the result cap.
        /// </summary>
        internal static string MissReply(string filePath, string content, string oldText, int maxCharacters)
        {
            const int Around = 3;
            var fileLines = content.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var wanted = oldText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(l => l.Trim()).ToArray();
            var hint = $" Read the lines with read_file (offset/limit) and retry with the exact text. The file has {fileLines.Length:N0} lines.";

            var (start, matched) = BestWindow(fileLines, wanted);
            var head = $"Error: old_text not found in {filePath}.";
            if (start < 0)
                return head + " No line in the file resembles it." + hint;
            if (matched == wanted.Count(w => w.Length > 0))
                head += " Every line of it is there apart from leading or trailing whitespace: check the indentation.";
            else
                head += " The closest lines are below.";

            var budget = Math.Min(4_000, ToolOutput.Budget(maxCharacters, head.Length + hint.Length + 16));
            var from = Math.Max(0, start - Around);
            var to = Math.Min(fileLines.Length, start + wanted.Length + Around);
            var shown = new System.Text.StringBuilder();
            for (var i = from; i < to; i++)
            {
                var line = $"{i + 1}: {fileLines[i]}\n";
                if (shown.Length + line.Length > budget) { shown.Append("…\n"); break; }
                shown.Append(line);
            }
            return head + hint + "\n```\n" + shown + "```";
        }

        // Where old_text's lines line up best with the file's, compared trimmed: the start line and how many lines matched.
        // When none matches exactly, the file line most like old_text's first non-blank line (shared character pairs), or
        // -1 when nothing comes close.
        private static (int Start, int Matched) BestWindow(string[] fileLines, string[] wanted)
        {
            var count = Math.Min(wanted.Length, 200);
            int bestStart = -1, bestMatched = 0;
            var trimmed = fileLines.Select(l => l.Trim()).ToArray();
            for (var i = 0; i < trimmed.Length; i++)
            {
                var matched = 0;
                for (var j = 0; j < count && i + j < trimmed.Length; j++)
                    if (wanted[j].Length > 0 && wanted[j] == trimmed[i + j]) matched++;
                if (matched > bestMatched) { bestMatched = matched; bestStart = i; }
            }
            if (bestStart >= 0) return (bestStart, bestMatched);

            var firstIndex = Array.FindIndex(wanted, w => w.Length > 0);
            if (firstIndex < 0) return (-1, 0);
            var first = wanted[firstIndex];
            double bestScore = 0.5;
            for (var i = 0; i < trimmed.Length; i++)
            {
                var score = Similarity(first, trimmed[i]);
                if (score > bestScore) { bestScore = score; bestStart = Math.Max(0, i - firstIndex); }
            }
            return (bestStart, 0);
        }

        // Dice coefficient over character pairs: 1 for equal strings, 0 for nothing in common.
        private static double Similarity(string a, string b)
        {
            if (a.Length < 2 || b.Length < 2) return a == b ? 1 : 0;
            var pairs = new Dictionary<(char, char), int>();
            for (var i = 0; i < a.Length - 1; i++)
                pairs[(a[i], a[i + 1])] = pairs.GetValueOrDefault((a[i], a[i + 1])) + 1;
            var shared = 0;
            for (var i = 0; i < b.Length - 1; i++)
                if (pairs.TryGetValue((b[i], b[i + 1]), out var n) && n > 0) { pairs[(b[i], b[i + 1])] = n - 1; shared++; }
            return 2.0 * shared / (a.Length - 1 + b.Length - 1);
        }

        private static int CountOccurrences(string text, string pattern)
        {
            int count = 0, index = 0;
            while ((index = text.IndexOf(pattern, index, StringComparison.Ordinal)) != -1)
            {
                count++;
                index += pattern.Length;
            }
            return count;
        }
    }
}
