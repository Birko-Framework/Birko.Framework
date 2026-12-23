using Birko.Helpers;

namespace Birko.AI.Tools
{
    public class RunCommandTool : Tool
    {
        /// <param name="sandbox">Prepares every request before it runs (TASK-1076); null runs it as built.</param>
        public RunCommandTool(ICommandSandbox? sandbox = null)
        {
            Sandbox = sandbox;
        }

        /// <summary>
        /// The tool's own sandbox: prepares every request before it runs, a clean environment, a wrapper such as
        /// <see cref="BubblewrapSandbox"/> (TASK-1076). Null runs the request as built, inheriting this process's environment.
        /// The agent's <see cref="Agents.Agent.CommandSandbox"/> takes precedence while it is set, and never replaces this one:
        /// see <see cref="EffectiveSandbox"/>.
        /// </summary>
        public ICommandSandbox? Sandbox { get; set; }

        /// <summary>
        /// The sandbox the owning agent hands down (<see cref="Agents.Agent.CommandSandbox"/>), kept apart from
        /// <see cref="Sandbox"/> (TASK-1125): the agent used to write its own into <see cref="Sandbox"/>, so an agent with none
        /// (the default) erased the sandbox a tool was built with, the first time its tools were rebuilt.
        /// </summary>
        internal ICommandSandbox? AgentSandbox { get; set; }

        /// <summary>What actually prepares a request: the agent's sandbox while one is set, else the tool's own.</summary>
        public ICommandSandbox? EffectiveSandbox => AgentSandbox ?? Sandbox;

        public override string Name => "run_command";
        public override string Description => "Run a command in the workspace directory and capture output. Pass command (and arguments) to run one program, or command_line to run a whole line through the shell (pipes, redirection, builtins).";
        public override object? InputSchema => new
        {
            type = "object",
            properties = new
            {
                // SH-L168: command runs one program with no shell. TASK-1102 (the user's decision): command_line runs a
                // whole line through the platform shell instead, so pipes, redirection and builtins work.
                command = new { type = "string", description = "Executable to run, with no shell. Use command_line instead for pipes, redirection or builtins" },
                arguments = new { type = "string", description = "Optional arguments string for command" },
                command_line = new { type = "string", description = "A whole command line run through the shell (/bin/sh -c on Linux and macOS, cmd /c on Windows, where it must be one line: join commands with &&). Use instead of command and arguments" },
                timeout_seconds = new { type = "number", description = "Optional timeout in seconds", @default = 120 }
            }
        };

        // Runs on ProcessRunner (TASK-534), the one process runner: both pipes drained concurrently, the tree killed on
        // timeout. The caller's cancellation propagates; it used to come back as "Error: Process timed out".
        public override async Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
        {
            try
            {
                var command = input.TryGetValue("command", out object? cv) ? cv?.ToString() : null;
                var arguments = input.TryGetValue("arguments", out object? value) ? value?.ToString() ?? string.Empty : string.Empty;
                var commandLine = input.TryGetValue("command_line", out object? lv) ? lv?.ToString() : null;
                var timeoutSeconds = input.TryGetValue("timeout_seconds", out object? tval) && int.TryParse(tval?.ToString(), out var t) ? t : 120;

                var useShell = !string.IsNullOrWhiteSpace(commandLine);
                if (useShell && (!string.IsNullOrWhiteSpace(command) || !string.IsNullOrEmpty(arguments)))
                    return "Error: pass either command_line or command (with arguments), not both; nothing was run.";
                if (!useShell && string.IsNullOrWhiteSpace(command))
                    return "Error: command or command_line is required; nothing was run.";
                // cmd /c reads its command only up to the first line break and drops the rest silently (TASK-1102's merge
                // gate); /bin/sh runs every line, so the same input would mean two things.
                if (useShell && OperatingSystem.IsWindows() && commandLine!.IndexOfAny(['\r', '\n']) >= 0)
                    return "Error: on Windows command_line must be one line (cmd runs only the first); join the commands with && and nothing was run.";

                if (string.IsNullOrWhiteSpace(workingDirectory) || !Directory.Exists(workingDirectory))
                    throw new ArgumentException("Invalid working directory");

                if (timeoutSeconds <= 0)
                    throw new ArgumentException("timeout_seconds must be positive");

                var request = (useShell ? ShellRequest(commandLine!) : new ProcessRunRequest(command!, []) { RawArguments = arguments }) with
                {
                    WorkingDirectory = workingDirectory,
                    Timeout = TimeSpan.FromSeconds(timeoutSeconds),
                };
                // TASK-1076: the sandbox decides what actually runs (environment, wrapper); never the request unprepared.
                if (EffectiveSandbox is { } sandbox)
                    request = sandbox.Prepare(request) ?? throw new InvalidOperationException("The command sandbox returned no request.");
                var result = await ProcessRunner.RunAsync(request, cancellationToken);

                // SH-L166: what the process printed before the timeout is the useful part; it was thrown away.
                if (result.TimedOut)
                {
                    var printed = string.Join("\n", new[] { result.StandardOutput, result.StandardError }.Where(s => s.Length > 0));
                    return Capped("Error: Process timed out" + (printed.Length > 0 ? "\n" + printed : ""));
                }

                // SH-M169: a failing command with no output used to read as success ("").
                if (result.ExitCode != 0)
                {
                    var output = string.Join("\n", new[] { result.StandardOutput, result.StandardError }.Where(s => s.Length > 0));
                    return Capped($"Error: the command exited with code {result.ExitCode}." + (output.Length > 0 ? "\n" + output : ""));
                }

                if (!string.IsNullOrEmpty(result.StandardError))
                    return Capped(result.StandardOutput.Length > 0 ? result.StandardOutput + "\n" + result.StandardError : result.StandardError);

                return Capped(result.StandardOutput);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
            {
                return $"Error: running command failed: {ex.Message}";
            }
        }
    
        /// <summary>
        /// The request that runs <paramref name="commandLine"/> through the platform shell (TASK-1102): <c>cmd /d /s /c "…"</c>
        /// on Windows (<c>/s</c> takes the line between the outer quotes literally, <c>/d</c> skips AutoRun), and
        /// <c>/bin/sh -c</c> elsewhere, the line passed as one argument so nothing re-quotes it.
        /// </summary>
        internal static ProcessRunRequest ShellRequest(string commandLine)
            => OperatingSystem.IsWindows()
                ? new ProcessRunRequest("cmd.exe", []) { RawArguments = "/d /s /c \"" + commandLine + "\"" }
                : new ProcessRunRequest("/bin/sh", ["-c", commandLine]);

        // TASK-1100: a command's output keeps its start and its end within the result cap (errors come last, and running the
        // command again to see the rest could repeat its effects).
        private string Capped(string output) => ToolOutput.CapHeadAndTail(output, Options?.MaxToolResultCharacters ?? 0);
    }
}
