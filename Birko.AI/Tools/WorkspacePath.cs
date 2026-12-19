using Birko.Helpers;

namespace Birko.AI.Tools
{
    /// <summary>
    /// How a file tool turns a model-supplied path into a full path (TASK-173, SH-L171): the one producer, so every file
    /// tool reads <c>/src/x.cs</c> the same way. <c>//</c>, drive-rooted and plain relative paths are read as before.
    /// A single leading '/' is ambiguous on Linux, where every absolute path starts with it (TASK-1067, DraCode's Docker
    /// images), so it is decided in this order:
    /// <list type="number">
    /// <item>absolute when that lands in the workspace or in an allowed external path;</item>
    /// <item>workspace-relative when its first segment exists in the workspace (<c>/src/a.ts</c>);</item>
    /// <item>absolute when its first segment exists at the file-system root (<c>/etc/passwd</c>), so the allow-list
    ///   refuses it by name instead of reporting a missing workspace file;</item>
    /// <item>otherwise workspace-relative, so a model can create <c>/newdir/a.ts</c>.</item>
    /// </list>
    /// A name in both the workspace and the root reads as the workspace's.
    /// </summary>
    internal static class WorkspacePath
    {
        /// <returns>The normalized workspace root and the full path of <paramref name="path"/> within (or outside) it.</returns>
        public static (string Root, string FullPath) Resolve(string workingDirectory, string path, IEnumerable<string>? allowedExternalPaths = null)
        {
            var root = Path.GetFullPath(workingDirectory);
            if (!path.StartsWith('/') || path.StartsWith("//"))
                return (root, Path.GetFullPath(Path.Combine(root, path)));

            var relative = Path.GetFullPath(Path.Combine(root, path[1..]));
            var absolute = Path.GetFullPath(path);
            bool UnderARoot(Func<string, string, bool> isUnder)
                => isUnder(absolute, root)
                   || allowedExternalPaths?.Any(a => !string.IsNullOrWhiteSpace(a) && isUnder(absolute, Path.GetFullPath(a))) == true;
            if (UnderARoot((p, d) => PathHelper.IsUnderDirectory(p, d)))
                return (root, absolute);

            var first = path[1..].Split('/', '\\').FirstOrDefault(s => s.Length > 0);
            if (first is null || Path.Exists(Path.Combine(root, first)))
                return (root, relative);
            // Matched only ignoring letter case, and its first segment is not in the workspace: the workspace's own path
            // spelled in other case, kept absolute so IsPathSafe refuses it off Windows. Read as workspace-relative it became
            // a nested 'ws/Home/u/ws/...' tree that write_file created and reported as written (TASK-1106's review). It
            // comes after the first-segment rule, so '/App/x' with an 'App' folder in a workspace '/app' stays the folder's
            // (its third review).
            if (UnderARoot(IsUnderIgnoringCase))
                return (root, absolute);
            var fileSystemRoot = Path.GetPathRoot(absolute);
            if (!string.IsNullOrEmpty(fileSystemRoot) && Path.Exists(Path.Combine(fileSystemRoot, first)))
                return (root, absolute);
            return (root, relative);
        }

        /// <summary>
        /// The path a destructive tool acts on: as given when that names an existing entry, else trimmed. A space is part
        /// of a name on Linux, so trimming first made <c>delete_file 'notes '</c> delete <c>notes</c> (TASK-1101's eleventh
        /// review); the trim stays for the stray whitespace a model adds around a name that has none.
        /// </summary>
        public static (string Root, string FullPath) ResolveForChange(string workingDirectory, string path, IEnumerable<string>? allowedExternalPaths)
        {
            if (path != path.Trim())
            {
                var asGiven = Resolve(workingDirectory, path, allowedExternalPaths);
                if (File.Exists(asGiven.FullPath) || Directory.Exists(asGiven.FullPath) || IsLink(asGiven.FullPath))
                    return asGiven;
            }
            return Resolve(workingDirectory, path.Trim(), allowedExternalPaths);
        }

        /// <summary>
        /// Why a destructive tool (delete_file, move_file; TASK-1101) must not touch <paramref name="fullPath"/>, or null when
        /// it may: outside the workspace and the allowed external paths, the workspace or an allowed path itself or anything
        /// that contains one (a recursive delete of an ancestor would take the workspace with it), or anything under (or
        /// named) <c>.git</c>, where a model's housekeeping would destroy the repository. Each check runs on the path as
        /// written and on where the file system takes it, so a link to <c>.git</c> or to the root is refused too
        /// (TASK-1101's merge gate); a Windows 8.3 alias (<c>GIT~1</c>) is already expanded by <see cref="Path.GetFullPath(string)"/>.
        /// </summary>
        public static string? RefuseDestructive(string root, string fullPath, IEnumerable<string>? allowedExternalPaths)
        {
            // Windows opens a segment without an NTFS stream suffix and trailing dots or spaces, so 'ws::$INDEX_ALLOCATION'
            // is the directory 'ws' and every textual comparison below would miss it. Such a segment is refused before any
            // of them (TASK-1101's fifth review; the earlier per-check stripping covered only .git).
            if (OperatingSystem.IsWindows() && HasAliasedSegment(fullPath))
                return "Error: Access denied. A path segment with ':' or a trailing dot or space is not accepted here.";
            // A link is deleted or moved itself, never what it points at, so it is judged where it sits: its directory
            // resolved, its own name kept (TASK-1101's merge gate: a link to a folder outside the workspace was refused).
            var isLink = IsLink(fullPath);
            var judged = fullPath;
            var parent = Path.GetDirectoryName(fullPath);
            if (isLink && !string.IsNullOrEmpty(parent))
                judged = parent;
            if (!PathHelper.IsPathSafe(judged, root, allowedExternalPaths))
                return "Error: Access denied. Path must be in workspace or an allowed external path.";
            // The same allowed paths IsPathSafe accepts (it skips only null and empty: a blank one is the current
            // directory), also as IsPathSafe resolves them, so every directory it lets through as a root is protected as
            // one (TASK-1101's fourth review); a root that cannot be resolved is still compared as written.
            var roots = Roots(root, allowedExternalPaths);
            var candidates = new List<string> { fullPath };
            try
            {
                candidates.Add(isLink && !string.IsNullOrEmpty(parent)
                    ? Path.Combine(PathHelper.ResolveLinks(parent), Path.GetFileName(fullPath))
                    : PathHelper.ResolveLinks(fullPath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return "Error: Access denied. The path could not be resolved.";
            }

            // Letter case: IsPathSafe compares it exactly off Windows (TASK-1106), so a case-variant sibling is refused above.
            // The path as written must also sit under a root, before any link is followed (a path through an outside link
            // into the workspace is not addressed from inside it; TASK-1106's review, a rule the removed exact-case check
            // carried too).
            if (!roots.Any(r => PathHelper.IsUnderDirectory(fullPath, r)))
                return "Error: Access denied. Path must be in workspace or an allowed external path.";

            // Letter case in the guards below is decided by the disk, as everywhere (PathHelper.IsUnderDirectory, TASK-1106):
            // '/p/WS' is the root '/p/ws' on a case-insensitive volume and a different directory on a case-sensitive one.
            foreach (var candidate in candidates)
            {
                if (roots.Any(r => PathHelper.IsUnderDirectory(r, candidate, whenUnsure: true)))
                    return "Error: Access denied. The workspace root, an allowed path's root, or a directory holding one cannot be deleted or moved.";
                // Read from every root the path is under, so a .git above an allowed path that sits inside it is seen too
                // (TASK-1101's fifth review: only the longest root was read).
                var containing = roots.Where(r => PathHelper.IsUnderDirectory(candidate, r, whenUnsure: true)).ToList();
                var relatives = containing.Count > 0 ? containing.Select(r => candidate[System.Math.Min(candidate.Length, Path.TrimEndingDirectorySeparator(r).Length)..]) : [candidate];
                if (relatives.Any(rel => rel.Split('/', '\\').Any(s => SegmentName(s).Equals(".git", StringComparison.OrdinalIgnoreCase))))
                    return "Error: Access denied. Files under .git cannot be deleted or moved by a tool; use git.";
            }
            return null;
        }

        /// <summary>
        /// The name a path segment opens on Windows: without an NTFS stream suffix (<c>.git::$INDEX_ALLOCATION</c> opens
        /// <c>.git</c>) and without trailing dots and spaces (TASK-1101's merge gate). On Linux a ':' is an ordinary
        /// character, so a name cut there is compared too, which only ever refuses more.
        /// </summary>
        private static string SegmentName(string segment)
        {
            var colon = segment.IndexOf(':');
            return (colon >= 0 ? segment[..colon] : segment).TrimEnd('.', ' ');
        }

        /// <summary>
        /// The mount points at or under <paramref name="directory"/>, from <c>/proc/self/mountinfo</c> on Linux, so a
        /// recursive delete never crosses into another file system (a Docker bind mount would lose the host's files;
        /// TASK-1101's fourth review). Empty on Windows, where a mount point is a reparse point a recursive delete does not
        /// enter. <b>Null</b> means "unknown", never "none", and the caller refuses: on Linux when the table cannot be read
        /// (ninth review), and on every other system, which has no such table (macOS: a share or disk image under the
        /// workspace would be emptied; tenth review, the user's decision).
        /// </summary>
        internal static IReadOnlyList<string>? MountPointsUnder(string directory, string table = "/proc/self/mountinfo")
        {
            if (OperatingSystem.IsWindows()) return [];
            if (!OperatingSystem.IsLinux()) return null;
            string[] lines;
            try { lines = File.ReadAllLines(table); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
            var resolved = directory;
            try { resolved = PathHelper.ResolveLinks(directory); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            var found = new List<string>();
            foreach (var line in lines)
            {
                var fields = line.Split(' ');
                if (fields.Length < 5) continue;
                var mountPoint = UnescapeOctal(fields[4]);
                if (PathHelper.IsUnderDirectory(mountPoint, directory, whenUnsure: true) || PathHelper.IsUnderDirectory(mountPoint, resolved, whenUnsure: true))
                    found.Add(mountPoint);
            }
            return found;
        }

        // mountinfo writes a space, a tab, a newline and a backslash in a path as \040, \011, \012 and \134.
        private static string UnescapeOctal(string field)
        {
            if (!field.Contains('\\')) return field;
            var sb = new System.Text.StringBuilder(field.Length);
            for (var i = 0; i < field.Length; i++)
            {
                if (field[i] == '\\' && i + 3 < field.Length && IsOctal(field[i + 1]) && IsOctal(field[i + 2]) && IsOctal(field[i + 3]))
                {
                    sb.Append((char)Convert.ToInt32(field.Substring(i + 1, 3), 8));
                    i += 3;
                }
                else sb.Append(field[i]);
            }
            return sb.ToString();
        }

        private static bool IsOctal(char c) => c is >= '0' and <= '7';

        // A segment after the drive with a ':' (an NTFS stream) or ending in '.' or ' ', which Windows drops on open.
        private static bool HasAliasedSegment(string fullPath)
        {
            var rootLength = Path.GetPathRoot(fullPath)?.Length ?? 0;
            return fullPath[rootLength..].Split('/', '\\').Any(s => s.Length > 0 && s != "." && s != ".."
                && (s.Contains(':') || s.EndsWith('.') || s.EndsWith(' ')));
        }

        /// <summary>The workspace root and every allowed path, as written and resolved, as <see cref="RefuseDestructive"/> compares them.</summary>
        internal static List<string> Roots(string root, IEnumerable<string>? allowedExternalPaths)
        {
            var roots = new List<string> { root };
            foreach (var allowed in allowedExternalPaths ?? [])
            {
                if (string.IsNullOrEmpty(allowed)) continue;
                try { roots.Add(Path.GetFullPath(allowed)); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { }
                try { roots.Add(PathHelper.ResolveLinks(allowed)); }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { }
            }
            foreach (var r in roots.ToList())
            {
                try { roots.Add(PathHelper.ResolveLinks(r)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return roots;
        }

        /// <summary>
        /// Text containment with letter case ignored, no disk involved: only for <see cref="Resolve"/>, to keep a path that
        /// spells the workspace (or an allowed path) in other case absolute, so <see cref="PathHelper.IsPathSafe(string, string, IEnumerable{string}?)"/>
        /// decides it on the disk (TASK-1106). Every guard asks <see cref="PathHelper.IsUnderDirectory"/>.
        /// </summary>
        internal static bool IsUnderIgnoringCase(string path, string directory)
        {
            var dir = Path.TrimEndingDirectorySeparator(directory);
            var full = Path.TrimEndingDirectorySeparator(path);
            if (string.Equals(full, dir, StringComparison.OrdinalIgnoreCase)) return true;
            // A root ('/', 'C:\\') keeps its separator when trimmed.
            var prefix = dir.EndsWith(Path.DirectorySeparatorChar) || dir.EndsWith(Path.AltDirectorySeparatorChar) ? dir : dir + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || (prefix == dir + Path.DirectorySeparatorChar && full.StartsWith(dir + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsLink(string path)
        {
            try { return new FileInfo(path).LinkTarget != null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }
    }
}
