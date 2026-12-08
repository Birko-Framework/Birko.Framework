using System.Text;
using Birko.Helpers;

namespace Birko.AI.Tools
{
    /// <summary>What a <see cref="BubblewrapSandbox"/> lets a command see and do.</summary>
    public sealed record BubblewrapOptions
    {
        /// <summary>Paths bound read-write at the same place (the project folder, say).</summary>
        public IReadOnlyList<string> WritablePaths { get; init; } = [];

        /// <summary>Paths bound read-only at the same place.</summary>
        public IReadOnlyList<string> ReadOnlyPaths { get; init; } = [];

        /// <summary>
        /// System paths bound read-only, each only when it exists: by default <c>/usr</c>, <c>/bin</c>, <c>/sbin</c>,
        /// <c>/lib</c>, <c>/lib64</c>, <c>/etc</c> and <c>/opt</c>.
        /// </summary>
        public IReadOnlyList<string> SystemPaths { get; init; } = DefaultSystemPaths;

        /// <summary>Whether the command may use the network; when false it runs in a network namespace of its own.</summary>
        public bool AllowNetwork { get; init; }

        /// <summary>The system paths bound when <see cref="SystemPaths"/> is not set.</summary>
        public static readonly IReadOnlyList<string> DefaultSystemPaths = ["/usr", "/bin", "/sbin", "/lib", "/lib64", "/etc", "/opt"];
    }

    /// <summary>
    /// Runs a command under bubblewrap (<c>bwrap</c>) on Linux (TASK-1076, for DraCode's TASK-245): the command sees only
    /// the bound paths, a fresh <c>/tmp</c>, <c>/dev</c> and <c>/proc</c>, and with <see cref="BubblewrapOptions.AllowNetwork"/>
    /// off no network. It dies with its parent, runs in a new session (no terminal injection), keeps the request's working
    /// directory, and keeps the request's environment: with <see cref="ProcessRunRequest.InheritEnvironment"/> false the
    /// caller supplies <c>HOME</c>, <c>PATH</c> and the rest. The working directory must be among the bound paths.
    /// </summary>
    /// <remarks>
    /// Check <see cref="IsAvailable"/> first: on Windows, without <c>bwrap</c>, or where the kernel refuses unprivileged
    /// user namespaces, the wrapped command would fail to start.
    /// </remarks>
    public sealed class BubblewrapSandbox : ICommandSandbox
    {
        /// <summary>The bubblewrap executable, resolved through <c>PATH</c>.</summary>
        public const string Executable = "bwrap";

        private static readonly Lazy<bool> _available = new(Probe);

        private readonly BubblewrapOptions _options;

        public BubblewrapSandbox(BubblewrapOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        /// <summary>
        /// Whether bubblewrap can run here: Linux, <c>bwrap</c> installed, and user namespaces allowed. Probed once
        /// (<c>bwrap --ro-bind / / true</c>) and cached for the process.
        /// </summary>
        public static bool IsAvailable() => _available.Value;

        public ProcessRunRequest Prepare(ProcessRunRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var wrapper = WrapperArguments(request.WorkingDirectory);
            if (request.RawArguments != null)
            {
                // The command's own arguments stay one raw string, split by the runtime as before; only bwrap's options
                // and the program name are quoted in front of it.
                var raw = new StringBuilder();
                foreach (var argument in wrapper.Append("--").Append(request.FileName))
                    raw.Append(Quote(argument)).Append(' ');
                raw.Append(request.RawArguments);
                return request with { FileName = Executable, Arguments = [], RawArguments = raw.ToString() };
            }
            return request with
            {
                FileName = Executable,
                Arguments = [.. wrapper, "--", request.FileName, .. request.Arguments],
            };
        }

        /// <summary>bubblewrap's options for this sandbox, everything before the <c>--</c>.</summary>
        public IEnumerable<string> WrapperArguments(string? workingDirectory)
        {
            var args = new List<string> { "--die-with-parent", "--new-session" };
            // The fresh /tmp, /dev and /proc first: bubblewrap mounts in order, so a bind under /tmp (a workspace in the
            // temp folder) made before the tmpfs would be hidden by it.
            args.AddRange(["--tmpfs", "/tmp", "--dev", "/dev", "--proc", "/proc"]);
            foreach (var path in _options.SystemPaths.Where(Exists))
                args.AddRange(["--ro-bind", path, path]);
            foreach (var path in _options.ReadOnlyPaths)
                args.AddRange(["--ro-bind", path, path]);
            foreach (var path in _options.WritablePaths)
                args.AddRange(["--bind", path, path]);
            if (!_options.AllowNetwork)
                args.Add("--unshare-net");
            if (!string.IsNullOrEmpty(workingDirectory))
                args.AddRange(["--chdir", workingDirectory]);
            return args;
        }

        private static bool Exists(string path) => Directory.Exists(path) || File.Exists(path);

        /// <summary>Quotes one argument for the runtime's command-line splitting (the rules ProcessStartInfo.Arguments uses).</summary>
        internal static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '\n', '"', '\\']) < 0)
                return argument;
            var sb = new StringBuilder("\"");
            var backslashes = 0;
            foreach (var c in argument)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"') { sb.Append('\\', backslashes * 2 + 1).Append('"'); backslashes = 0; continue; }
                sb.Append('\\', backslashes).Append(c);
                backslashes = 0;
            }
            sb.Append('\\', backslashes * 2).Append('"');
            return sb.ToString();
        }

        private static bool Probe()
        {
            if (!OperatingSystem.IsLinux()) return false;
            try
            {
                var result = ProcessRunner.RunAsync(new ProcessRunRequest(Executable, ["--ro-bind", "/", "/", "true"])
                {
                    Timeout = TimeSpan.FromSeconds(10),
                }).GetAwaiter().GetResult();
                return result.Succeeded;
            }
            catch (Exception)
            {
                return false; // not installed (Win32Exception), or refused
            }
        }
    }
}
