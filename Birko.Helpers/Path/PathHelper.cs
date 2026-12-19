namespace Birko.Helpers
{
    public static class PathHelper
    {
        /// <summary>
        /// Gets the canonical path with correct capitalization from the filesystem.
        /// On Windows, returns the actual path with proper case. On other platforms, returns the full path.
        /// </summary>
        public static string GetCanonicalPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            var fullPath = Path.GetFullPath(path);

            if (OperatingSystem.IsWindows())
            {
                try
                {
                    if (Directory.Exists(fullPath))
                        return new DirectoryInfo(fullPath).FullName;
                    else if (File.Exists(fullPath))
                        return new FileInfo(fullPath).FullName;
                }
                catch
                {
                    // If we can't get the actual case, fall through
                }
            }

            return fullPath;
        }

        /// <summary>
        /// Whether <paramref name="path"/> is inside <paramref name="workingDirectory"/>, judged by where the filesystem
        /// takes it: every symlink and junction on the way is followed (TASK-1038), so a link inside the workspace that
        /// points outside it is refused. See <see cref="ResolveLinks"/>.
        /// </summary>
        public static bool IsPathSafe(string path, string workingDirectory)
            => IsPathSafe(path, workingDirectory, null);

        /// <summary>
        /// Checks if a path is safe to access, considering both the workspace and allowed external paths, each judged by
        /// where the filesystem takes it (symlinks and junctions followed, TASK-1038). A path that cannot be resolved (a
        /// link loop, a directory it may not read) is refused. Letter case as <see cref="IsUnderDirectory"/> compares it.
        /// </summary>
        /// <remarks>
        /// A check, not a lock: a link created between this call and the open (time of check, time of use) is not seen.
        /// </remarks>
        public static bool IsPathSafe(string path, string workingDirectory, IEnumerable<string>? allowedExternalPaths)
        {
            string fullPath;
            string workingPath;
            try
            {
                fullPath = ResolveLinks(path);
                workingPath = ResolveLinks(workingDirectory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            if (IsUnderDirectory(fullPath, workingPath))
                return true;

            if (allowedExternalPaths != null)
            {
                foreach (var allowed in allowedExternalPaths)
                {
                    if (string.IsNullOrEmpty(allowed))
                        continue;

                    string allowedFull;
                    try { allowedFull = ResolveLinks(allowed); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                    if (IsUnderDirectory(fullPath, allowedFull))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// <paramref name="path"/> made absolute with every symlink and junction among its existing components replaced by
        /// what it points to, the way the filesystem resolves it (TASK-1038). Components that do not exist yet are appended
        /// as they are, so a file about to be created is judged by its deepest existing, resolved ancestor.
        /// <c>..</c> is applied as the OS applies it, which differs: Windows normalizes the path text first, so
        /// <c>link\..</c> is the link's own parent; Linux resolves it against what the link points to. Getting this wrong is
        /// a bypass, not a false refusal: a link deep inside the workspace plus enough <c>..</c> climbs out on Windows while a
        /// links-first walk keeps it inside (found at TASK-1038's review).
        /// </summary>
        /// <exception cref="IOException">More than 40 links on one path (a loop).</exception>
        public static string ResolveLinks(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            var hops = 0;
            return ResolveLinks(path, Directory.GetCurrentDirectory(), ref hops);
        }

        private static string ResolveLinks(string path, string baseDirectory, ref int hops)
        {
            // Not fully qualified (relative, root-relative "\dir", drive-relative "D:dir") resolves against the base: the
            // caller's directory, or for a link's target the directory holding the link, never the process's drive.
            var absolute = Path.IsPathFullyQualified(path)
                ? path
                : OperatingSystem.IsWindows() ? Path.GetFullPath(path, baseDirectory) : Path.Combine(baseDirectory, path);
            if (OperatingSystem.IsWindows())
            {
                absolute = Path.GetFullPath(absolute);   // ".." by text, before any link, as Windows opens the path
            }
            var root = Path.GetPathRoot(absolute)!;
            var current = Path.GetFullPath(root);
            var segments = absolute.Substring(root.Length).Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var segment in segments)
            {
                if (segment == ".") continue;
                if (segment == "..")
                {
                    current = Path.GetDirectoryName(current) ?? current;
                    continue;
                }

                var next = Path.Combine(current, segment);
                // A FileInfo reports a link whether it targets a file or a directory, and whether or not the target exists.
                var linkTarget = new FileInfo(next).LinkTarget;
                if (linkTarget == null)
                {
                    current = next;
                    continue;
                }

                if (++hops > 40) throw new IOException($"Too many symbolic links resolving '{path}'.");
                // The target may itself run through links (a parent of it, or a chain), so it is resolved the same way,
                // relative to the directory that holds the link.
                current = ResolveLinks(linkTarget, current, ref hops);
            }

            return current;
        }

        /// <summary>
        /// Checks if a path is exactly at or under a directory, using proper boundary matching.
        /// Prevents false matches where e.g. "C:\Source\Birko.Data" would match "C:\Source\Birko".
        /// </summary>
        /// <remarks>
        /// Letter case is decided by the file system, not by the operating system (TASK-1106, the user's decision, on
        /// measurement): an exact match is a match, and a match that differs only in case is one when the differing names
        /// are the same entry on disk (<see cref="IsSameEntry"/>). It ignored case everywhere, so on Linux '/home/u/WS'
        /// passed as inside '/home/u/ws', a different directory; a fixed "ignore on Windows" rule would still be wrong in
        /// a Windows folder made case-sensitive, and on a case-insensitive volume elsewhere (macOS's default).
        /// </remarks>
        /// <param name="whenUnsure">
        /// The answer when the disk cannot say whether two spellings are one folder (a parent that cannot be listed, a folder
        /// that cannot say whether it folds case): <c>false</c>, the default, for a check that allows what is inside; <c>true</c>
        /// for a guard that refuses what is inside (a root, a mount point, a link cycle), so both refuse when unsure
        /// (TASK-1106's reviews).
        /// </param>
        public static bool IsUnderDirectory(string fullPath, string directoryPath, bool whenUnsure = false)
        {
            // An empty directory contains nothing (review: "" matched every absolute path on Linux, as before).
            if (string.IsNullOrWhiteSpace(directoryPath) || string.IsNullOrWhiteSpace(fullPath)) return false;
            var normalizedDir = TrimSeparator(directoryPath);
            var normalizedPath = TrimSeparator(fullPath);

            if (IsPrefix(normalizedPath, normalizedDir, StringComparison.Ordinal))
                return true;
            if (!IsPrefix(normalizedPath, normalizedDir, StringComparison.OrdinalIgnoreCase))
                return false;
            // Differs only in letter case: the same place when each differing name is the same entry on disk.
            return SameEntry(normalizedPath[..normalizedDir.Length], normalizedDir) switch
            {
                Answer.Yes => true,
                Answer.No => false,
                _ => whenUnsure,
            };
        }

        private enum Answer { No, Yes, Unknown }

        // Without a trailing separator, except a root ('/', 'C:\'), which keeps it, on both sides alike (review: a root was
        // trimmed on one side only, so '/' was not inside '/').
        private static string TrimSeparator(string path)
        {
            // One separator on Windows, so 'C:/' and 'C:\' are one root (review: mixed separators stopped matching a root).
            if (OperatingSystem.IsWindows()) path = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
            var root = Path.GetPathRoot(path);
            if (!string.IsNullOrEmpty(root) && path.Length <= root.Length) return path;
            return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private static bool IsPrefix(string path, string dir, StringComparison comparison)
        {
            if (string.Equals(path, dir, comparison)) return true;
            if (dir.EndsWith(Path.DirectorySeparatorChar) || dir.EndsWith(Path.AltDirectorySeparatorChar))
                return path.StartsWith(dir, comparison);
            return path.StartsWith(dir + Path.DirectorySeparatorChar, comparison)
                || path.StartsWith(dir + Path.AltDirectorySeparatorChar, comparison);
        }

        /// <summary>
        /// Whether two full paths that differ only in letter case name the same entry, asked of the file system without
        /// writing (TASK-1106, measured on Windows NTFS, a case-sensitive Windows folder, Linux ext4 and tmpfs): for each
        /// name that differs, both spellings open something and the parent does not list both of them exactly. On a
        /// case-insensitive volume the parent lists one spelling and the other opens it by folding; on a case-sensitive one
        /// a second spelling either opens nothing or is an entry of its own. A drive letter is case-insensitive.
        /// "The same" needs positive evidence: the listing finds the real entry, and not both spellings. When the disk cannot
        /// answer (reviews; the user's decisions): one spelling opens and the other does not, which on a folding volume
        /// cannot happen, so they are different; neither opens (a folder not made yet), so the nearest folder that exists is
        /// asked whether it folds case (<see cref="FoldsCase"/>; a new folder inherits that), and an unknown answer is
        /// "different"; both open but the parent cannot be listed, so they are different, which refuses rather than letting
        /// a separate folder through.
        /// </summary>
        public static bool IsSameEntry(string a, string b) => SameEntry(a, b) == Answer.Yes;

        private static Answer SameEntry(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.Ordinal)) return Answer.Yes;
            if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return Answer.No;
            var rootA = Path.GetPathRoot(a) ?? "";
            var rootB = Path.GetPathRoot(b) ?? "";
            if (!string.Equals(rootA, rootB, StringComparison.OrdinalIgnoreCase)) return Answer.No;
            var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
            var segmentsA = a[rootA.Length..].Split(separators, StringSplitOptions.RemoveEmptyEntries);
            var segmentsB = b[rootB.Length..].Split(separators, StringSplitOptions.RemoveEmptyEntries);
            if (segmentsA.Length != segmentsB.Length) return Answer.No;
            try
            {
                var parent = rootA;
                for (var i = 0; i < segmentsA.Length; i++)
                {
                    if (!string.Equals(segmentsA[i], segmentsB[i], StringComparison.Ordinal))
                    {
                        var pathA = Path.Combine(parent, segmentsA[i]);
                        var pathB = Path.Combine(parent, segmentsB[i]);
                        var existsA = Path.Exists(pathA);
                        var existsB = Path.Exists(pathB);
                        if (existsA != existsB) return Answer.No;
                        if (!existsA)
                        {
                            // Nothing below exists either: the rest is decided by whether this folder folds case.
                            return Folds(parent);
                        }
                        // Both spellings as patterns: in a Windows folder made case-sensitive the pattern is case-sensitive too.
                        var listed = ListedLike(parent, segmentsA[i]);
                        listed.UnionWith(ListedLike(parent, segmentsB[i]));
                        // The same only on evidence: the real entry found, and not both spellings listed (review: a listing
                        // that found neither, 'ws.' or a short name, read as "the same").
                        if (listed.Contains(segmentsA[i]) && listed.Contains(segmentsB[i])) return Answer.No;
                        if (listed.Count == 0) return Answer.Unknown;
                    }
                    parent = Path.Combine(parent, segmentsA[i]);
                }
                return Answer.Yes;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return Answer.Unknown; // the parent cannot be listed: unknown, which every caller refuses (the user's decision)
            }
        }

        /// <summary>
        /// Whether a folder that exists folds the case of names in it, asked of one of its entries: the entry's name with
        /// its letters' case swapped opens it, and is not listed as an entry of its own. A folder made case-sensitive on
        /// Windows answers no. A folder that cannot answer (no entry with a letter, not listable) is unknown: its parent may
        /// follow another rule (a folder made case-sensitive under a folding drive; review), so it is not asked, and every
        /// caller refuses when unsure. <see cref="FoldsCase"/> reads unknown as no.
        /// </summary>
        public static bool FoldsCase(string directory) => Folds(directory) == Answer.Yes;

        private static Answer Folds(string directory)
        {
            try
            {
                var name = Directory.EnumerateFileSystemEntries(directory, "*", new EnumerationOptions { AttributesToSkip = 0 })
                    .Select(Path.GetFileName)
                    .FirstOrDefault(n => n != null && n.Any(c => char.ToUpperInvariant(c) != char.ToLowerInvariant(c)));
                if (name is null) return Answer.Unknown;
                var swapped = new string(name.Select(c => char.IsUpper(c) ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c)).ToArray());
                if (!Path.Exists(Path.Combine(directory, swapped))) return Answer.No;
                var listed = ListedLike(directory, name);
                listed.UnionWith(ListedLike(directory, swapped));
                return listed.Contains(name) && listed.Contains(swapped) ? Answer.No : Answer.Yes;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return Answer.Unknown;
            }
        }

        // The parent's entries whose names equal name ignoring case, as listed. The name is the search pattern, so the
        // system filters (a temp folder of 500,000 entries: 0.3 ms, against 806 ms for the whole listing; measured); a
        // name with a character the simple pattern reads specially ('*', '?', and '\', its escape), legal in a Linux name,
        // lists everything instead (review).
        private static HashSet<string> ListedLike(string parent, string name)
        {
            // The full listing keeps hidden entries (every dot-name on Linux) and only the names equal to name ignoring case,
            // as the pattern does. (A review said the listing skipped hidden entries; measured, the parameterless listing it
            // used does not, so it answered right; this states the same rule explicitly.)
            var entries = name.IndexOfAny(['*', '?', '\\']) >= 0
                ? Directory.EnumerateFileSystemEntries(parent, "*", new EnumerationOptions { AttributesToSkip = 0 })
                    .Where(e => string.Equals(Path.GetFileName(e), name, StringComparison.OrdinalIgnoreCase))
                : Directory.EnumerateFileSystemEntries(parent, name, new EnumerationOptions
                {
                    MatchCasing = MatchCasing.CaseInsensitive,
                    MatchType = MatchType.Simple,
                    AttributesToSkip = 0,
                });
            return entries.Select(Path.GetFileName).Where(n => n != null).Select(n => n!).ToHashSet(StringComparer.Ordinal);
        }
    }
}
