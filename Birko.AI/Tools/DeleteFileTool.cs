namespace Birko.AI.Tools
{
    /// <summary>
    /// Deletes a file or a directory in the workspace (TASK-1101, the user's decision: files and directories). Without it an
    /// agent deleted through <c>run_command</c> (<c>rm</c>, <c>del</c>), which small models get wrong per OS and which no
    /// workspace path check covers. A directory is deleted when empty, or with <c>recursive=true</c> as a whole tree. Never
    /// the workspace root, an allowed path's root, or anything under <c>.git</c>; a tree that holds a <c>.git</c> (a nested
    /// repository) is refused too.
    /// </summary>
    public class DeleteFileTool : Tool
    {
        public override string Name => "delete_file";
        public override string Description => "Delete a file or a directory in the workspace. A non-empty directory needs recursive=true.";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                path = new { type = "string", description = "Path to the file or directory relative to workspace root" },
                recursive = new { type = "boolean", description = "Delete a non-empty directory with everything in it", @default = false }
            },
            required = new[] { "path" }
        };

        public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var path = input.TryGetValue("path", out var p) ? p?.ToString() : null;
                if (string.IsNullOrWhiteSpace(path))
                    return Task.FromResult("Error: path is required.");
                var recursive = input.TryGetValue("recursive", out var r) && bool.TryParse(r?.ToString(), out var rp) && rp;

                var (root, resolved) = WorkspacePath.ResolveForChange(workingDirectory, path, Options?.AllowedExternalPaths);
                // 'link/' is followed by the file system, so the link would be judged and deleted as its target (TASK-1101's
                // third review).
                var fullPath = Path.TrimEndingDirectorySeparator(resolved);
                if (WorkspacePath.RefuseDestructive(root, fullPath, Options?.AllowedExternalPaths) is { } refused)
                    return Task.FromResult(refused);

                if (WorkspacePath.IsLink(fullPath))
                {
                    // Only the link goes; what it points at is never looked into or touched. File or directory is the
                    // link's own kind, which a link whose target is gone still has (TASK-1101's fourth review).
                    if ((File.GetAttributes(fullPath) & FileAttributes.Directory) != 0) Directory.Delete(fullPath, recursive: false);
                    else File.Delete(fullPath);
                    return Task.FromResult("OK");
                }
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    return Task.FromResult("OK");
                }
                if (!Directory.Exists(fullPath))
                    return Task.FromResult($"Error: '{path}' does not exist; nothing was deleted.");

                var hasEntries = Directory.EnumerateFileSystemEntries(fullPath, "*", new EnumerationOptions { AttributesToSkip = 0 }).Any();
                if (hasEntries && !recursive)
                    return Task.FromResult($"Error: directory '{path}' is not empty and was not deleted. Pass recursive=true to delete it with everything in it.");
                // The mount check first: the .git scan below would otherwise walk a mounted file system, or loop through a
                // bind mount of an ancestor, before being refused anyway (TASK-1101's eighth review).
                var mounts = WorkspacePath.MountPointsUnder(fullPath);
                if (mounts is { Count: > 0 })
                    // Named relative to the workspace, so the refusal does not describe the host's layout (eleventh review).
                    return Task.FromResult($"Error: Access denied. '{path}' is or holds a mounted file system ({string.Join(", ", mounts.Select(m => Path.GetRelativePath(root, m)))}) and was not deleted.");
                if (mounts is null && hasEntries)
                    return Task.FromResult($"Error: Access denied. Mounted file systems cannot be listed here, so '{path}' could hold one; it was not deleted. Delete its files, then the empty directory.");
                if (hasEntries && ContainsGit(fullPath, cancellationToken))
                    return Task.FromResult($"Error: Access denied. '{path}' contains a .git repository and was not deleted; use git.");

                try
                {
                    Directory.Delete(fullPath, recursive);
                }
                catch (Exception ex) when (recursive && ex is IOException or UnauthorizedAccessException)
                {
                    // A recursive delete is not atomic: what came before the failing entry is already gone.
                    return Task.FromResult($"Error: deleting '{path}' failed part way: {ex.Message} Some of its contents may already be deleted; list it to see what is left.");
                }
                return Task.FromResult("OK");
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
            {
                return Task.FromResult($"Error: deleting failed: {ex.Message}");
            }
        }

        // Walks every directory the recursive delete would enter: a link is not followed (deleting a tree removes a link,
        // never what it points at), but any other reparse point (a cloud-files placeholder, a deduplicated folder) is
        // entered, as Directory.Delete enters it (TASK-1101's sixth review: every reparse point was skipped).
        private static bool ContainsGit(string directory, CancellationToken cancellationToken)
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };
            var pending = new Stack<string>();
            pending.Push(directory);
            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                foreach (var entry in Directory.EnumerateFileSystemEntries(pending.Pop(), "*", options))
                {
                    if (Path.GetFileName(entry).Equals(".git", StringComparison.OrdinalIgnoreCase)) return true;
                    if (Directory.Exists(entry) && !WorkspacePath.IsLink(entry)) pending.Push(entry);
                }
            }
            return false;
        }
    }
}
