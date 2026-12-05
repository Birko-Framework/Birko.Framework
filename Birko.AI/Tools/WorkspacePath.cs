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
            if (PathHelper.IsUnderDirectory(absolute, root)
                || allowedExternalPaths?.Any(a => !string.IsNullOrWhiteSpace(a) && PathHelper.IsUnderDirectory(absolute, Path.GetFullPath(a))) == true)
                return (root, absolute);

            var first = path[1..].Split('/', '\\').FirstOrDefault(s => s.Length > 0);
            if (first is null || Path.Exists(Path.Combine(root, first)))
                return (root, relative);
            var fileSystemRoot = Path.GetPathRoot(absolute);
            if (!string.IsNullOrEmpty(fileSystemRoot) && Path.Exists(Path.Combine(fileSystemRoot, first)))
                return (root, absolute);
            return (root, relative);
        }
    }
}
