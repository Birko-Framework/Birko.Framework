namespace Birko.AI.Tools
{
    /// <summary>
    /// Moves or renames a file or a directory in the workspace (TASK-1101, the user's decision: files and directories). Both
    /// ends pass the same checks as <see cref="DeleteFileTool"/>: in the workspace or an allowed path, never a root, never
    /// under <c>.git</c>. An existing file at the destination is replaced only with <c>overwrite=true</c>, as write_file
    /// does; an existing directory at the destination is never replaced.
    /// </summary>
    public class MoveFileTool : Tool
    {
        public override string Name => "move_file";
        public override string Description => "Move or rename a file or a directory in the workspace.";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                source_path = new { type = "string", description = "Path of the file or directory to move, relative to workspace root" },
                destination_path = new { type = "string", description = "New path, relative to workspace root" },
                overwrite = new { type = "boolean", description = "Replace an existing file at the destination", @default = false },
                create_directories = new { type = "boolean", description = "Create the destination's directories if they do not exist", @default = true }
            },
            required = new[] { "source_path", "destination_path" }
        };

        public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var source = input.TryGetValue("source_path", out var s) ? s?.ToString() : null;
                var destination = input.TryGetValue("destination_path", out var d) ? d?.ToString() : null;
                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination))
                    return Task.FromResult("Error: source_path and destination_path are required.");
                var overwrite = input.TryGetValue("overwrite", out var o) && bool.TryParse(o?.ToString(), out var op) && op;
                var createDirs = !input.TryGetValue("create_directories", out var c) || !bool.TryParse(c?.ToString(), out var cp) || cp;

                var allowed = Options?.AllowedExternalPaths;
                var (root, fromResolved) = WorkspacePath.ResolveForChange(workingDirectory, source, allowed);
                var (_, toResolved) = WorkspacePath.ResolveForChange(workingDirectory, destination, allowed);
                // 'link/' is followed by the file system, so a link would be moved as its target (TASK-1101's third review).
                var from = Path.TrimEndingDirectorySeparator(fromResolved);
                var to = Path.TrimEndingDirectorySeparator(toResolved);
                if (WorkspacePath.RefuseDestructive(root, from, allowed) is { } refusedFrom)
                    return Task.FromResult(refusedFrom);
                if (WorkspacePath.RefuseDestructive(root, to, allowed) is { } refusedTo)
                    return Task.FromResult(refusedTo);

                // A link is moved as itself, also when its target is gone (TASK-1101's fourth review).
                var isLink = WorkspacePath.IsLink(from);
                var isFile = isLink ? (File.GetAttributes(from) & FileAttributes.Directory) == 0 : File.Exists(from);
                // A move that cannot rename (another file system) copies, and copying a link copies what it points at; a
                // link to something outside the allowed paths would bring that content in (TASK-1101's fifth review).
                if (isLink && LinkTargetExists(from) && !LinkTargetIsInside(from, root, allowed))
                    return Task.FromResult($"Error: Access denied. '{source}' is a link to something outside the workspace and is not moved; delete it and create the link again.");
                // A relative link keeps its text, so from its new directory it can lead outside, a dangling one included
                // (TASK-1101's eleventh review: only where it led before the move was checked).
                if (isLink && !MovedLinkTargetIsInside(from, to, root, allowed))
                    return Task.FromResult($"Error: Access denied. Moved there, the link '{source}' would lead outside the workspace; it was not moved.");
                if (!isLink && !isFile && !Directory.Exists(from))
                    return Task.FromResult($"Error: '{source}' does not exist; nothing was moved.");
                if (string.Equals(from, to, StringComparison.Ordinal))
                    return Task.FromResult("Error: source_path and destination_path are the same; nothing was moved.");

                // A move that cannot rename copies onto the destination, following a link there, so a link at the
                // destination would be written through to wherever it points (TASK-1101's eighth review).
                if (WorkspacePath.IsLink(to))
                    return Task.FromResult($"Error: '{destination}' is a link and was not replaced; delete it first.");

                // A rename that changes only letter case finds itself at the destination on a case-insensitive file system;
                // on a case-sensitive one the other spelling can be a different entry, which the checks below must see
                // (TASK-1101's merge gate), so it counts only when no entry has the destination's exact name.
                var caseOnlyRename = string.Equals(from, to, StringComparison.OrdinalIgnoreCase) && !ExistsExactly(to);
                if (!caseOnlyRename && Directory.Exists(to))
                    return Task.FromResult($"Error: '{destination}' is an existing directory and was not replaced. Name the full destination path, including the new name.");
                if (!caseOnlyRename && File.Exists(to) && (!isFile || !overwrite))
                    return Task.FromResult(isFile
                        ? $"Error: '{destination}' already exists and was not replaced. Pass overwrite=true to replace it."
                        : $"Error: '{destination}' is an existing file and was not replaced by a directory.");

                var dir = Path.GetDirectoryName(to);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    if (!createDirs) return Task.FromResult($"Error: Directory does not exist: {dir}");
                    Directory.CreateDirectory(dir);
                }

                if (isFile) File.Move(from, to, overwrite);
                else Directory.Move(from, to);
                return Task.FromResult("OK");
            }
            catch (Exception ex)
            {
                return Task.FromResult($"Error: moving failed: {ex.Message}");
            }
        }

        // Where the link finally leads is inside: IsPathSafe follows it, and compares letter case as the file system does
        // (TASK-1106).
        private static bool LinkTargetIsInside(string link, string root, IEnumerable<string>? allowed)
            => Birko.Helpers.PathHelper.IsPathSafe(link, root, allowed);

        private static bool MovedLinkTargetIsInside(string link, string destination, string root, IEnumerable<string>? allowed)
        {
            var target = new FileInfo(link).LinkTarget;
            if (target is null) return true;
            var destinationDirectory = Path.GetDirectoryName(destination) ?? root;
            var combined = Path.IsPathRooted(target) ? target : Path.Combine(destinationDirectory, target);
            string leadsTo;
            try { leadsTo = Path.GetFullPath(combined); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { return false; }
            // Its target text must land under a root as written (TASK-1106's review: only where it resolved was checked, so
            // a target through an outside link passed), and where it resolves must be inside too. Off Windows the resolution
            // gets the text uncollapsed, because Linux follows a link before '..' ('inner/../../x' with inner a link leads
            // elsewhere than its text says; TASK-1101's code collapsed it first).
            var roots = WorkspacePath.Roots(root, allowed);
            if (!roots.Any(r => Birko.Helpers.PathHelper.IsUnderDirectory(leadsTo, r))) return false;
            return Birko.Helpers.PathHelper.IsPathSafe(OperatingSystem.IsWindows() ? leadsTo : combined, root, allowed);
        }

        // A link whose final target is gone has nothing to copy.
        private static bool LinkTargetExists(string link)
        {
            try
            {
                FileSystemInfo info = (File.GetAttributes(link) & FileAttributes.Directory) != 0 ? new DirectoryInfo(link) : new FileInfo(link);
                return info.ResolveLinkTarget(returnFinalTarget: true)?.Exists == true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        }

        private static bool ExistsExactly(string path)
        {
            var dir = Path.GetDirectoryName(path);
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            return Directory.EnumerateFileSystemEntries(dir, "*", new EnumerationOptions { AttributesToSkip = 0 })
                .Any(e => string.Equals(Path.GetFileName(e), name, StringComparison.Ordinal));
        }
    }
}
