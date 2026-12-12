using Birko.AI.Tools;
using Birko.Helpers;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1076, live on Linux: what a command run under <see cref="BubblewrapSandbox"/> can and cannot reach. These need
    /// bubblewrap and unprivileged user namespaces; where <see cref="BubblewrapSandbox.IsAvailable"/> is false they return
    /// early, unless <c>BIRKO_REQUIRE_BWRAP</c> is set (build-and-test sets it), which makes that a failure.
    /// </summary>
    public sealed class Task1076BubblewrapLinuxTests : IDisposable
    {
        private readonly string _root = Directory.CreateTempSubdirectory("birko-t1076-").FullName;

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        private static bool Ready()
        {
            if (BubblewrapSandbox.IsAvailable()) return true;
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_BWRAP")))
                throw new InvalidOperationException("BIRKO_REQUIRE_BWRAP is set but bubblewrap cannot run here (installed? user namespaces allowed?).");
            return false;
        }

        private string Dir(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

        private static Task<ProcessRunResult> Run(BubblewrapOptions options, string workingDirectory, string script)
            => ProcessRunner.RunAsync(new BubblewrapSandbox(options).Prepare(new ProcessRunRequest("/bin/sh", ["-c", script])
            {
                WorkingDirectory = workingDirectory,
                Timeout = TimeSpan.FromSeconds(30),
            }));

        [Fact]
        public async Task A_path_outside_the_binds_is_not_visible()
        {
            if (!Ready()) return;
            var work = Dir("work");
            var outside = Dir("outside");
            var secret = Path.Combine(outside, "secret.txt");
            await File.WriteAllTextAsync(secret, "hidden");

            var result = await Run(new BubblewrapOptions { WritablePaths = [work] }, work, $"cat '{secret}'");

            result.ExitCode.Should().NotBe(0, "the file exists on the host but not inside the sandbox");
            result.StandardOutput.Should().NotContain("hidden");
        }

        [Fact]
        public async Task A_writable_bind_is_writable_and_the_write_reaches_the_host()
        {
            if (!Ready()) return;
            var work = Dir("work");

            var result = await Run(new BubblewrapOptions { WritablePaths = [work] }, work, "echo written > out.txt && pwd");

            result.ExitCode.Should().Be(0, result.StandardError);
            result.StandardOutput.Trim().Should().Be(work, "the working directory is kept");
            (await File.ReadAllTextAsync(Path.Combine(work, "out.txt"))).Trim().Should().Be("written");
        }

        /// <summary>
        /// TASK-1080: a sandbox started from a thread that then exits must not die with that thread. bwrap's
        /// --die-with-parent is PR_SET_PDEATHSIG, which fires when the THREAD that forked bwrap exits; the runner forked on
        /// the caller's thread, so this command was killed (exit 137) every time.
        /// </summary>
        [Fact]
        public async Task A_sandbox_started_from_a_thread_that_exits_keeps_running()
        {
            if (!Ready()) return;
            var work = Dir("work");
            Task<ProcessRunResult>? run = null;
            var caller = new Thread(() =>
            {
                run = Run(new BubblewrapOptions { WritablePaths = [work] }, work, "sleep 0.5; echo survived");
                Thread.Sleep(150); // long enough for bwrap to arm its parent-death signal, then this thread ends
            });
            caller.Start();
            caller.Join();

            var result = await run!;

            result.ExitCode.Should().Be(0, $"the starting thread ended, not the process (stderr: {result.StandardError})");
            result.StandardOutput.Trim().Should().Be("survived");
        }

        [Fact]
        public async Task A_read_only_bind_is_readable_but_not_writable()
        {
            if (!Ready()) return;
            var work = Dir("work");
            var granted = Dir("granted");
            await File.WriteAllTextAsync(Path.Combine(granted, "in.txt"), "readable");

            var read = await Run(new BubblewrapOptions { WritablePaths = [work], ReadOnlyPaths = [granted] }, work, $"cat '{granted}/in.txt'");
            var write = await Run(new BubblewrapOptions { WritablePaths = [work], ReadOnlyPaths = [granted] }, work, $"echo x > '{granted}/new.txt'");

            read.StandardOutput.Should().Contain("readable");
            write.ExitCode.Should().NotBe(0);
            File.Exists(Path.Combine(granted, "new.txt")).Should().BeFalse();
        }

        [Fact]
        public async Task With_network_off_a_connect_is_blocked()
        {
            if (!Ready()) return;
            var work = Dir("work");

            // No interface but a downed loopback exists in the new network namespace.
            var result = await Run(new BubblewrapOptions { WritablePaths = [work] }, work, "cat /proc/net/dev | tail -n +3 | cut -d: -f1 | tr -d ' '");
            var connect = await Run(new BubblewrapOptions { WritablePaths = [work] }, work,
                "if command -v bash >/dev/null; then bash -c 'exec 3<>/dev/tcp/1.1.1.1/53'; else exit 1; fi");

            result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().Equal("lo");
            connect.ExitCode.Should().NotBe(0, "a TCP connect from inside the sandbox must fail");
        }

        [Fact]
        public async Task The_requests_environment_passes_through_and_nothing_of_the_parents_does()
        {
            if (!Ready()) return;
            var work = Dir("work");
            Environment.SetEnvironmentVariable("BIRKO_T1076_HOST_SECRET", "s3cret");
            try
            {
                var request = new BubblewrapSandbox(new BubblewrapOptions { WritablePaths = [work] })
                    .Prepare(new ProcessRunRequest("/usr/bin/env", [])
                    {
                        WorkingDirectory = work,
                        InheritEnvironment = false,
                        Environment = new Dictionary<string, string?> { ["PATH"] = "/usr/bin:/bin", ["HOME"] = work },
                    });

                var result = await ProcessRunner.RunAsync(request);

                result.ExitCode.Should().Be(0, result.StandardError);
                result.StandardOutput.Should().Contain($"HOME={work}").And.NotContain("BIRKO_T1076_HOST_SECRET");
            }
            finally
            {
                Environment.SetEnvironmentVariable("BIRKO_T1076_HOST_SECRET", null);
            }
        }

        [Fact]
        public async Task A_raw_argument_string_still_works_under_the_wrapper()
        {
            if (!Ready()) return;
            var work = Dir("with space");

            var result = await ProcessRunner.RunAsync(new BubblewrapSandbox(new BubblewrapOptions { WritablePaths = [work] })
                .Prepare(new ProcessRunRequest("/bin/sh", []) { RawArguments = "-c \"echo raw && pwd\"", WorkingDirectory = work }));

            result.ExitCode.Should().Be(0, result.StandardError);
            result.StandardOutput.Should().Contain("raw").And.Contain(work);
        }
    }
}
