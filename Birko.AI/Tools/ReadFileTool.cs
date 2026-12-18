using Birko.Helpers;

namespace Birko.AI.Tools
{
    public class ReadFileTool : Tool
    {
        public override string Name => "read_file";
        public override string Description => "Read the contents of a file in the workspace.";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                file_path = new { type = "string", description = "Path to the file relative to workspace root" },
                offset = new { type = "integer", description = "Optional first line to read (1-based). Use it to read a long file in pages." },
                limit = new { type = "integer", description = "Optional number of lines to read from offset." },
                from_char = new { type = "integer", description = "Optional first character (1-based) of the offset line, for a line too long for one page." }
            },
            required = new[] { "file_path" }
        };

        public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var filePath = input["file_path"].ToString()?.Trim();
                if (string.IsNullOrEmpty(filePath))
                    throw new ArgumentException("file_path is required");

                var (normalizedWorkingDir, fullPath) = WorkspacePath.Resolve(workingDirectory, filePath, Options?.AllowedExternalPaths);

                if (!PathHelper.IsPathSafe(fullPath, normalizedWorkingDir, Options?.AllowedExternalPaths))
                    return Task.FromResult("Error: Access denied. Path must be in workspace or an allowed external path.");

                // TASK-1100: a long file is read in pages; a page is whole lines within the result cap, and says where the next
                // one starts, so a file larger than the cap is still read in full, a page at a time.
                var offset = ReadInt(input, "offset");
                var limit = ReadInt(input, "limit");
                var max = Options?.MaxToolResultCharacters ?? 0;
                var fromChar = ReadInt(input, "from_char");
                if (offset == null && limit == null && fromChar == null)
                {
                    var whole = File.ReadAllText(fullPath);
                    if (max <= 0 || whole.Length <= max) return Task.FromResult(whole);
                }
                var budget = ToolOutput.Budget(max);
                // A page keeps the file's own line ending (TASK-1100's merge gate: rejoined with "\n", a CRLF file read as text
                // that its next edit_file could not match).
                var raw = File.ReadAllText(fullPath);
                var newline = raw.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                var lines = raw.Split('\n').Select(l => l.EndsWith('\r') ? l[..^1] : l).ToArray();
                if (lines.Length > 0 && lines[^1].Length == 0 && raw.EndsWith('\n')) lines = lines[..^1];
                var first = Math.Max(1, offset ?? 1);
                if (first > lines.Length && lines.Length > 0)
                    return Task.FromResult($"Error: offset {first} is past the end of the file ({lines.Length} lines).");
                var last = limit is { } n && n > 0 ? Math.Min(lines.Length, first + n - 1) : lines.Length;
                // TASK-1100's merge gate: one line longer than a page (minified code, a JSON blob) is paged by characters.
                var firstLine = lines.Length == 0 ? string.Empty : lines[first - 1];
                var startChar = Math.Max(1, fromChar ?? 1);
                if (lines.Length > 0 && (startChar > 1 || firstLine.Length > budget))
                {
                    if (startChar > firstLine.Length && firstLine.Length > 0)
                        return Task.FromResult($"Error: from_char {startChar} is past the end of line {first} ({firstLine.Length} characters).");
                    var take = Math.Min(budget, firstLine.Length - (startChar - 1));
                    var piece = firstLine.Substring(startChar - 1, take);
                    var endChar = startChar - 1 + take;
                    var next = endChar < firstLine.Length
                        ? $"Read on with offset={first} and from_char={endChar + 1}."
                        : first < lines.Length ? $"Read on with offset={first + 1}." : "That is the end of the file.";
                    return Task.FromResult(piece + $"\n\n[Line {first} of {lines.Length}, characters {startChar}-{endChar} of {firstLine.Length}. {next}]");
                }
                var page = new System.Text.StringBuilder();
                var shownTo = first - 1;
                for (var i = first; i <= last; i++)
                {
                    var line = lines[i - 1];
                    if (max > 0 && page.Length + line.Length + 1 > budget && i > first) break;
                    page.Append(line).Append(newline);
                    shownTo = i;
                }
                if (shownTo < lines.Length)
                    page.Append($"\n[Lines {first}-{shownTo} of {lines.Length}. Read on with offset={shownTo + 1}.]");
                return Task.FromResult(page.ToString());
            }
            catch (Exception ex)
            {
                return Task.FromResult($"Error: reading file failed: {ex.Message}");
            }
        }
    
        private static int? ReadInt(Dictionary<string, object> input, string key)
            => input.TryGetValue(key, out var raw) && int.TryParse(raw?.ToString(), out var value) ? value : null;
    }
}
