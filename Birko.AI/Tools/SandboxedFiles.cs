using Birko.Helpers;

namespace Birko.AI.Tools
{
    /// <summary>
    /// The files under a directory that a file tool may list or read (TASK-1039, CR-H148): the one producer for
    /// <c>search_code</c> and <c>list_files</c>. Checking only the starting directory is not enough, because an
    /// enumeration walks into directory links and yields file links, and either may point outside the sandbox.
    /// </summary>
    /// <remarks>
    /// The walk is done here, one directory at a time, rather than by the recursive enumeration. A file or directory that is
    /// a link (symlink or junction) is judged by <see cref="PathHelper.IsPathSafe(string, string, IEnumerable{string}?)"/>
    /// and skipped when refused; anything else is inside a directory already judged, so it needs no check of its own. A
    /// directory link pointing inside is walked, under the path it was reached by, unless it points at the directory being
    /// walked or one of its ancestors: that is a cycle, the only thing that could loop, and only cycles are cut. A target
    /// reached both through a link and under its own name is listed under both, as the enumeration listed a junction's
    /// content before, rather than hiding the real directory behind whichever path was met first. Paths are yielded as
    /// reached, so the caller shows them relative to the workspace. Hard links cannot be told apart and are out of scope;
    /// so is a link created between this check and the read (time of check, time of use, as for TASK-1038).
    /// </remarks>
    internal static class SandboxedFiles
    {
        /// <param name="directory">The directory to start from; the caller has already judged it safe.</param>
        public static IEnumerable<string> Enumerate(
            string directory, string pattern, bool recursive,
            string workingDirectory, IEnumerable<string>? allowedExternalPaths,
            CancellationToken cancellationToken = default,
            IReadOnlyCollection<string>? ignoredDirectories = null, ICollection<string>? skipped = null)
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false };
            // Directories are enumerated with nothing skipped, so an ignored one is named even when it is hidden (on Linux
            // and macOS every dot-name is, so .git was skipped unnamed: TASK-1100's CI run); the hidden and system ones are
            // then skipped as the default options skip them, except with no ignore list (include_ignored), which walks
            // everything, as the "Not walked" note promises (TASK-1101's merge gate: .git was still skipped).
            var directoryOptions = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
            var allowed = allowedExternalPaths?.ToList();
            string resolvedStart;
            try { resolvedStart = PathHelper.ResolveLinks(directory); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { yield break; }

            // Each pending directory carries the resolved directories it was reached through, itself last.
            var pending = new Stack<(string Path, string Resolved, ImmutableChain Chain)>();
            pending.Push((directory, resolvedStart, new ImmutableChain(resolvedStart, null)));

            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (current, resolved, chain) = pending.Pop();

                foreach (var file in Directory.EnumerateFiles(current, pattern, options))
                {
                    if (IsLink(file) && !PathHelper.IsPathSafe(file, workingDirectory, allowed))
                        continue;
                    yield return file;
                }

                if (!recursive)
                    continue;

                foreach (var sub in Directory.EnumerateDirectories(current, "*", directoryOptions))
                {
                    // TASK-1100: the configured directories (.git, node_modules, bin, obj) are not walked into unless asked.
                    if (ignoredDirectories != null && ignoredDirectories.Contains(Path.GetFileName(sub), StringComparer.OrdinalIgnoreCase))
                    {
                        skipped?.Add(Path.GetFileName(sub));
                        continue;
                    }
                    if (ignoredDirectories != null && IsHiddenOrSystem(sub))
                        continue;
                    string subResolved;
                    if (IsLink(sub))
                    {
                        if (!PathHelper.IsPathSafe(sub, workingDirectory, allowed))
                            continue;
                        try { subResolved = PathHelper.ResolveLinks(sub); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                        // A cycle: the target contains a directory on the way here, so walking it reaches this link again.
                        if (chain.AnyUnder(subResolved))
                            continue;
                    }
                    else
                    {
                        // A real directory cannot close a cycle; it is where its parent resolved to, plus its name.
                        subResolved = Path.Combine(resolved, Path.GetFileName(sub));
                    }

                    pending.Push((sub, subResolved, new ImmutableChain(subResolved, chain)));
                }
            }
        }

        /// <summary>The resolved directories one walk descended through, shared between siblings.</summary>
        private sealed class ImmutableChain
        {
            private readonly string _resolved;
            private readonly ImmutableChain? _parent;

            public ImmutableChain(string resolved, ImmutableChain? parent)
            {
                _resolved = resolved;
                _parent = parent;
            }

            /// <summary>Whether any directory on the chain is <paramref name="directory"/> or inside it.</summary>
            public bool AnyUnder(string directory)
            {
                for (var link = this; link != null; link = link._parent)
                {
                    // Letter case decided by the disk (TASK-1106): a link to a folder spelled in other case is a cycle on a
                    // case-insensitive volume, and another folder on a case-sensitive one.
                    if (PathHelper.IsUnderDirectory(link._resolved, directory, whenUnsure: true))
                        return true;
                }
                return false;
            }
        }

        // What EnumerationOptions skips by default; an entry whose attributes cannot be read is skipped as well.
        private static bool IsHiddenOrSystem(string path)
        {
            try { return (File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System)) != 0; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        }

        private static bool IsLink(string path)
        {
            try { return new FileInfo(path).LinkTarget != null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        }
    }
}
