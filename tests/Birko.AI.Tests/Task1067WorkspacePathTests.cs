using System.Runtime.InteropServices;
using Birko.AI;
using Birko.AI.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1067, for DraCode's TASK-008 (its Docker images run on Linux). A leading '/' meant "relative to the
    /// workspace" for every file tool, which on Linux re-rooted every absolute path: a path into the workspace was nested
    /// inside it, an allowed external path could never be reached, and a path outside read a missing workspace file
    /// instead of being refused. The tests use this machine's real absolute paths written with a leading '/' (the drive
    /// dropped on Windows), so on Linux, as in CI, they are the case DraCode hit.
    /// </summary>
    public sealed class Task1067WorkspacePathTests : IDisposable
    {
        private static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        private readonly string _work = Directory.CreateTempSubdirectory("birko_t1067_ws_").FullName;
        private readonly string _external = Directory.CreateTempSubdirectory("birko_t1067_ext_").FullName;
        private readonly string _outside = Directory.CreateTempSubdirectory("birko_t1067_out_").FullName;

        public Task1067WorkspacePathTests()
        {
            Directory.CreateDirectory(Path.Combine(_work, "src"));
            File.WriteAllText(Path.Combine(_work, "src", "a.ts"), "inside");
            File.WriteAllText(Path.Combine(_external, "shared.txt"), "external");
            File.WriteAllText(Path.Combine(_outside, "secret.txt"), "secret");
        }

        public void Dispose()
        {
            foreach (var dir in new[] { _work, _external, _outside })
                Directory.Delete(dir, recursive: true);
        }

        /// <summary>A full path written as a model on Linux writes it: '/' first, '/' between, no drive.</summary>
        private static string Rooted(string fullPath)
        {
            var slashed = (IsWindows ? fullPath[Path.GetPathRoot(fullPath)!.Length..] : fullPath.TrimStart('/')).Replace('\\', '/');
            var rooted = "/" + slashed;
            Path.GetFullPath(rooted).Should().Be(fullPath, "the precondition: '/' resolves on the drive the temp folder is on");
            return rooted;
        }

        private static Task<string> Read(string work, string path, AgentOptions? options = null)
            => new ReadFileTool { Options = options ?? new AgentOptions() }.ExecuteAsync(work, new() { ["file_path"] = path });

        [Fact]
        public async Task An_absolute_path_into_the_workspace_is_read_where_it_points()
        {
            (await Read(_work, Rooted(Path.Combine(_work, "src", "a.ts")))).Should().Be("inside");
        }

        [Fact]
        public async Task An_absolute_path_into_an_allowed_external_path_is_reached()
        {
            var options = new AgentOptions { AllowedExternalPaths = { _external } };

            (await Read(_work, Rooted(Path.Combine(_external, "shared.txt")), options)).Should().Be("external");
        }

        [Fact]
        public async Task An_absolute_path_outside_both_is_refused_by_the_allow_list()
        {
            var result = await Read(_work, Rooted(Path.Combine(_outside, "secret.txt")));

            result.Should().StartWith("Error: Access denied", "not a missing file inside the workspace");
        }

        [Fact]
        public async Task A_leading_slash_on_a_workspace_folder_is_still_workspace_relative()
        {
            (await Read(_work, "/src/a.ts")).Should().Be("inside");
        }

        [Fact]
        public async Task A_leading_slash_on_a_new_folder_creates_it_in_the_workspace()
        {
            var result = await new WriteFileTool { Options = new AgentOptions() }
                .ExecuteAsync(_work, new() { ["file_path"] = "/t1067-new/b.ts", ["content"] = "new" });

            result.Should().NotStartWith("Error:");
            File.ReadAllText(Path.Combine(_work, "t1067-new", "b.ts")).Should().Be("new");
        }

        [Fact]
        public async Task List_and_search_read_a_leading_slash_like_the_other_file_tools()
        {
            var options = new AgentOptions();

            (await new ListFilesTool { Options = options }.ExecuteAsync(_work, new() { ["directory"] = "/src" }))
                .Should().Contain("a.ts");
            (await new SearchCodeTool { Options = options }.ExecuteAsync(_work, new() { ["query"] = "inside", ["directory"] = "/src" }))
                .Should().Contain("a.ts");
            (await new ListFilesTool { Options = options }.ExecuteAsync(_work, new() { ["directory"] = Rooted(Path.Combine(_work, "src")) }))
                .Should().Contain("a.ts");
        }
    }
}
