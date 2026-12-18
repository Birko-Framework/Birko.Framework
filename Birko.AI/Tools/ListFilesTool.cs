using Birko.Helpers;

namespace Birko.AI.Tools
{
    public class ListFilesTool : Tool
    {
        public override string Name => "list_files";
        public override string Description => "List files in the workspace or a subdirectory.";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                directory = new { type = "string", description = "Optional path relative to workspace root" },
                recursive = new { type = "boolean", description = "List files recursively", @default = false },
                include_ignored = new { type = "boolean", description = "Also walk the ignored directories (.git, node_modules, bin, obj by default)", @default = false }
            }
        };

        public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var relDir = input.TryGetValue("directory", out var dirVal) ? dirVal?.ToString()?.Trim() : null;
                var recursive = input.TryGetValue("recursive", out var recVal) && bool.TryParse(recVal?.ToString(), out var recParsed) && recParsed;

                var normalizedWorkingDir = Path.GetFullPath(workingDirectory);

                string targetDir;
                if (string.IsNullOrWhiteSpace(relDir) || relDir == "." || relDir == "./")
                {
                    targetDir = normalizedWorkingDir;
                }
                else
                {
                    targetDir = WorkspacePath.Resolve(normalizedWorkingDir, relDir!, Options?.AllowedExternalPaths).FullPath;
                }

                if (!PathHelper.IsPathSafe(targetDir, normalizedWorkingDir, Options?.AllowedExternalPaths))
                    return Task.FromResult($"Error: Access denied. Path must be in workspace or an allowed external path.");

                if (!Directory.Exists(targetDir))
                    return Task.FromResult($"Error: Directory not found: {relDir ?? "."}");

                // TASK-1039: a link met in the tree is judged as read_file judges a path, not trusted because the start was.
                var skipped = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                var files = SandboxedFiles.Enumerate(targetDir, "*", recursive, normalizedWorkingDir, Options?.AllowedExternalPaths, cancellationToken,
                        IgnoredFor(input), skipped)
                    .Select(p => Path.GetRelativePath(normalizedWorkingDir, p))
                    .OrderBy(p => p)
                    .ToList();

                var notWalked = skipped.Count > 0
                    ? $"Not walked: {string.Join(", ", skipped)} (pass include_ignored=true, or list one directly)."
                    : null;
                if (files.Count == 0)
                    return Task.FromResult($"No files found in: {relDir ?? "."}" + (notWalked != null ? Environment.NewLine + notWalked : ""));

                var result = new System.Text.StringBuilder();
                result.AppendLine($"Files in {(string.IsNullOrEmpty(relDir) ? "." : relDir)}:");
                if (notWalked != null) result.AppendLine(notWalked);
                result.AppendLine();

                foreach (var file in files)
                    result.AppendLine($"  {file}");

                result.AppendLine();
                result.AppendLine($"Total: {files.Count} file(s)");
                return Task.FromResult(ToolOutput.Cap(result.ToString(), Options?.MaxToolResultCharacters ?? 0,
                    "List a subdirectory, or without recursive, to see the rest."));
            }
            catch (Exception ex)
            {
                return Task.FromResult($"Error: listing files failed: {ex.Message}");
            }
        }
    
        // TASK-1100: the directories not walked into, from the agent's options, unless the call asks for them.
        private IReadOnlyCollection<string>? IgnoredFor(Dictionary<string, object> input)
            => input.TryGetValue("include_ignored", out var raw) && bool.TryParse(raw?.ToString(), out var include) && include
                ? null
                : Options?.IgnoredDirectories ?? (IReadOnlyCollection<string>)Birko.AI.AgentOptions.DefaultIgnoredDirectories;
    }
}
