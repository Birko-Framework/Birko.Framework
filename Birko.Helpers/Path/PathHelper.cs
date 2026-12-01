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
        /// link loop, a directory it may not read) is refused. Uses case-insensitive comparison.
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
        /// Uses case-insensitive comparison on Windows.
        /// </summary>
        public static bool IsUnderDirectory(string fullPath, string directoryPath)
        {
            var normalizedDir = directoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var normalizedPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(normalizedPath, normalizedDir, StringComparison.OrdinalIgnoreCase))
                return true;

            string dirWithPrimarySep = normalizedDir + Path.DirectorySeparatorChar;
            string dirWithAltSep = normalizedDir + Path.AltDirectorySeparatorChar;
            return normalizedPath.StartsWith(dirWithPrimarySep, StringComparison.OrdinalIgnoreCase) ||
                   normalizedPath.StartsWith(dirWithAltSep, StringComparison.OrdinalIgnoreCase);
        }
    }
}
