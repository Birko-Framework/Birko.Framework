using Birko.AI.Agents;
using Birko.AI.Models;
using Birko.AI.Providers;
using Birko.AI.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1101..1103, the follow-ups of TASK-1100's review (the user's decisions, 2026-12-19). Measured before: an agent
    /// had no tool to delete or move a file and used rm / del / mv through run_command, outside every path check;
    /// run_command could not run a pipe or a redirection without the model building a shell call itself; edit_file answered
    /// every miss with up to 8,000 characters of the file's head, and an old_text written with \n never matched a \r\n file.
    /// </summary>
    public class Task1101To1103FileAndCommandToolsTests : IDisposable
    {
        private readonly string _workspace = Path.Combine(Path.GetTempPath(), "birko-task1101-" + Guid.NewGuid().ToString("N"));
        private readonly string _outside = Path.Combine(Path.GetTempPath(), "birko-task1101-out-" + Guid.NewGuid().ToString("N"));

        public Task1101To1103FileAndCommandToolsTests()
        {
            Directory.CreateDirectory(_workspace);
            Directory.CreateDirectory(_outside);
        }

        public void Dispose()
        {
            foreach (var dir in new[] { _workspace, _outside })
                try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }

        private string At(params string[] parts) => Path.Combine(new[] { _workspace }.Concat(parts).ToArray());

        private void WriteFile(string relative, string content = "x")
        {
            var path = At(relative.Split('/'));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        private static Dictionary<string, object> In(params (string Key, object Value)[] pairs) => pairs.ToDictionary(p => p.Key, p => p.Value);

        private sealed class NoProvider : ILlmProvider
        {
            public string Name => "none";
            public Action<string, string>? MessageCallback { get; set; }
            public Task<LlmResponse> SendMessageAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<LlmStreamingResponse> SendMessageStreamingAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private sealed class TestAgent() : Agent(new NoProvider(), new AgentOptions())
        {
            protected override string SystemPrompt => "test";
        }

        // ── TASK-1101: delete_file and move_file ──

        [Fact]
        public void Delete_and_move_are_in_the_default_set()
            => new TestAgent().OfferedTools.Select(t => t.Name).Should().Contain(new[] { "delete_file", "move_file" });

        [Fact]
        public async Task Delete_file_deletes_a_file_and_refuses_a_missing_one()
        {
            WriteFile("a.txt");
            var tool = new DeleteFileTool();

            (await tool.ExecuteAsync(_workspace, In(("path", "a.txt")))).Should().Be("OK");
            File.Exists(At("a.txt")).Should().BeFalse();
            (await tool.ExecuteAsync(_workspace, In(("path", "a.txt")))).Should().StartWith("Error:").And.Contain("does not exist");
        }

        [Fact]
        public async Task Delete_file_deletes_an_empty_directory_and_a_full_one_only_when_recursive()
        {
            Directory.CreateDirectory(At("empty"));
            WriteFile("full/sub/a.txt");
            File.WriteAllText(At("full", ".hidden"), "x");
            var tool = new DeleteFileTool();

            (await tool.ExecuteAsync(_workspace, In(("path", "empty")))).Should().Be("OK");
            Directory.Exists(At("empty")).Should().BeFalse();

            (await tool.ExecuteAsync(_workspace, In(("path", "full")))).Should().StartWith("Error:").And.Contain("recursive=true");
            Directory.Exists(At("full")).Should().BeTrue("nothing is deleted without recursive");

            (await tool.ExecuteAsync(_workspace, In(("path", "full"), ("recursive", true)))).Should().Be("OK");
            Directory.Exists(At("full")).Should().BeFalse();
        }

        [Fact]
        public async Task A_directory_holding_only_a_hidden_file_is_not_empty()
        {
            Directory.CreateDirectory(At("d"));
            File.WriteAllText(At("d", ".env"), "x");
            File.SetAttributes(At("d", ".env"), FileAttributes.Hidden);

            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "d")))).Should().Contain("is not empty");
        }

        [Fact]
        public async Task Delete_file_refuses_outside_the_workspace_the_root_and_git()
        {
            var outsideFile = Path.Combine(_outside, "keep.txt");
            File.WriteAllText(outsideFile, "x");
            WriteFile(".git/HEAD");
            WriteFile("nested/.git/HEAD");
            WriteFile("nested/a.txt");
            var tool = new DeleteFileTool();

            (await tool.ExecuteAsync(_workspace, In(("path", outsideFile)))).Should().Contain("Access denied");
            (await tool.ExecuteAsync(_workspace, In(("path", "../" + Path.GetFileName(_outside) + "/keep.txt")))).Should().Contain("Access denied");
            (await tool.ExecuteAsync(_workspace, In(("path", "."), ("recursive", true)))).Should().Contain("workspace root");
            (await tool.ExecuteAsync(_workspace, In(("path", ".git"), ("recursive", true)))).Should().Contain(".git");
            (await tool.ExecuteAsync(_workspace, In(("path", ".git/HEAD")))).Should().Contain(".git");
            (await tool.ExecuteAsync(_workspace, In(("path", "nested"), ("recursive", true)))).Should().Contain("contains a .git repository");

            File.Exists(outsideFile).Should().BeTrue();
            File.Exists(At(".git", "HEAD")).Should().BeTrue();
            File.Exists(At("nested", "a.txt")).Should().BeTrue();
        }

        // TASK-1101's merge gate: the refusals ran on the path as written, so another name for .git or the root passed them.
        [Fact]
        public async Task A_link_to_git_or_to_the_root_is_refused()
        {
            WriteFile(".git/HEAD", "ref");
            try
            {
                Directory.CreateSymbolicLink(At("g"), At(".git"));
                Directory.CreateSymbolicLink(At("here"), _workspace);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return; // no right to create links here (Windows without developer mode)
            }

            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "g/HEAD")))).Should().Contain("Access denied");
            (await new MoveFileTool().ExecuteAsync(_workspace, In(("source_path", "g/HEAD"), ("destination_path", "HEAD"))))
                .Should().Contain("Access denied");
            File.ReadAllText(At(".git", "HEAD")).Should().Be("ref");

            // Deleting the link itself removes only the link (TASK-1101's second review: it was judged by its target).
            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "here"), ("recursive", true)))).Should().Be("OK");
            Directory.Exists(At("here")).Should().BeFalse();
            File.ReadAllText(At(".git", "HEAD")).Should().Be("ref", "the workspace the link pointed at is untouched");
        }

        [Fact]
        public async Task A_link_to_a_folder_outside_the_workspace_can_be_deleted_and_only_the_link_goes()
        {
            File.WriteAllText(Path.Combine(_outside, "lib.txt"), "x");
            try { Directory.CreateSymbolicLink(At("vendor"), _outside); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }

            // With a trailing separator the file system follows the link (TASK-1101's third review): still only the link goes.
            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "vendor/"), ("recursive", true)))).Should().Be("OK");
            Directory.Exists(At("vendor")).Should().BeFalse();
            File.Exists(Path.Combine(_outside, "lib.txt")).Should().BeTrue();
        }

        // TASK-1101's fourth review: a link whose target is gone was neither deletable (Windows) nor movable.
        [Fact]
        public async Task A_dangling_link_can_be_deleted_and_moved()
        {
            var gone = At("gone");
            Directory.CreateDirectory(gone);
            try
            {
                Directory.CreateSymbolicLink(At("d1"), gone);
                Directory.CreateSymbolicLink(At("d2"), gone);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
            Directory.Delete(gone);

            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "d1")))).Should().Be("OK");
            (await new MoveFileTool().ExecuteAsync(_workspace, In(("source_path", "d2"), ("destination_path", "d3")))).Should().Be("OK");
            new FileInfo(At("d3")).LinkTarget.Should().NotBeNull("the link itself moved");
        }

        [Fact]
        public void The_mount_table_names_mount_points_under_a_directory()
        {
            if (!OperatingSystem.IsLinux()) { WorkspacePath.MountPointsUnder("/").Should().BeEmpty(); return; }

            WorkspacePath.MountPointsUnder("/").Should().Contain("/proc");
            WorkspacePath.MountPointsUnder("/proc").Should().Contain("/proc");
            WorkspacePath.MountPointsUnder(_workspace).Should().BeEmpty();
        }

        /// <summary>
        /// A recursive delete refuses a tree holding a mount. Needs a mount, so it runs only where the environment names one
        /// inside a writable parent (BIRKO_TASK1101_MOUNT, e.g. a privileged container with a tmpfs there).
        /// </summary>
        [Fact]
        public async Task A_tree_holding_a_mount_is_not_deleted()
        {
            var mount = Environment.GetEnvironmentVariable("BIRKO_TASK1101_MOUNT");
            if (string.IsNullOrEmpty(mount) || !Directory.Exists(mount)) return;
            var parent = Path.GetDirectoryName(mount)!;
            File.WriteAllText(Path.Combine(mount, "host.txt"), "x");
            Directory.CreateDirectory(Path.Combine(mount, ".git")); // the mount check comes before the .git scan (eighth review)

            (await new DeleteFileTool().ExecuteAsync(parent, In(("path", Path.GetFileName(mount)), ("recursive", true)))).Should().Contain("Access denied");
            var holder = Path.GetFileName(parent);
            (await new DeleteFileTool { Options = new AgentOptions { AllowedExternalPaths = new() { Path.GetDirectoryName(parent)! } } }
                .ExecuteAsync(_workspace, In(("path", parent), ("recursive", true)))).Should().Contain("mounted file system");
            File.Exists(Path.Combine(mount, "host.txt")).Should().BeTrue(holder);
        }

        [Fact]
        public void A_blank_allowed_path_cannot_open_the_current_directory_to_deletion()
        {
            var refused = WorkspacePath.RefuseDestructive(_workspace, Directory.GetCurrentDirectory(), new[] { "  " });

            refused.Should().StartWith("Error: Access denied", "a blank allowed path is the current directory to IsPathSafe, so it is a root here");
        }

        // TASK-1101's fifth review: a stream suffix also hid a root from the root check.
        [Fact]
        public async Task An_ntfs_stream_suffix_does_not_hide_a_root()
        {
            if (!OperatingSystem.IsWindows()) return;
            var workspace = Path.Combine(_outside, "ws");
            Directory.CreateDirectory(workspace);
            File.WriteAllText(Path.Combine(workspace, "a.txt"), "x");
            var tool = new DeleteFileTool { Options = new AgentOptions { AllowedExternalPaths = new() { _outside } } };

            (await tool.ExecuteAsync(workspace, In(("path", workspace + "::$INDEX_ALLOCATION"), ("recursive", true)))).Should().Contain("Access denied");
            File.Exists(Path.Combine(workspace, "a.txt")).Should().BeTrue();
        }

        // TASK-1101's fifth review: .git was read only below the longest root, so an allowed path inside .git hid it.
        [Fact]
        public async Task An_allowed_path_inside_git_does_not_open_it()
        {
            WriteFile(".git/hooks/pre-commit", "hook");
            var tool = new DeleteFileTool { Options = new AgentOptions { AllowedExternalPaths = new() { At(".git", "hooks") } } };

            (await tool.ExecuteAsync(_workspace, In(("path", At(".git", "hooks", "pre-commit"))))).Should().Contain(".git");
            File.Exists(At(".git", "hooks", "pre-commit")).Should().BeTrue();
        }

        // TASK-1101's fifth review: a move that copies (another file system) copies what a link points at.
        [Fact]
        public async Task A_link_to_outside_content_is_not_moved_but_a_link_inside_is()
        {
            File.WriteAllText(Path.Combine(_outside, "secret.txt"), "s");
            WriteFile("inside.txt", "i");
            try
            {
                File.CreateSymbolicLink(At("out"), Path.Combine(_outside, "secret.txt"));
                File.CreateSymbolicLink(At("in"), At("inside.txt"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
            var tool = new MoveFileTool();

            (await tool.ExecuteAsync(_workspace, In(("source_path", "out"), ("destination_path", "moved")))).Should().Contain("link to something outside");
            new FileInfo(At("out")).LinkTarget.Should().NotBeNull();
            (await tool.ExecuteAsync(_workspace, In(("source_path", "in"), ("destination_path", "in2")))).Should().Be("OK");
        }

        // TASK-1101's sixth review: on a case-sensitive file system a sibling spelled with other letter case passed as inside.
        [Fact]
        public async Task A_sibling_differing_only_in_case_is_outside()
        {
            var sibling = Path.Combine(Path.GetDirectoryName(_workspace)!, Path.GetFileName(_workspace).ToUpperInvariant());
            if (Directory.Exists(sibling)) return; // a case-insensitive file system: the same directory
            Directory.CreateDirectory(sibling);
            try
            {
                File.WriteAllText(Path.Combine(sibling, "important.txt"), "x");

                (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", Path.Combine(sibling, "important.txt"))))).Should().Contain("Access denied");
                (await new MoveFileTool().ExecuteAsync(_workspace, In(("source_path", Path.Combine(sibling, "important.txt")), ("destination_path", "stolen.txt"))))
                    .Should().Contain("Access denied");
                File.Exists(Path.Combine(sibling, "important.txt")).Should().BeTrue();

                // Through a link (seventh review): the written path is inside, what it touches is the sibling.
                Directory.CreateSymbolicLink(At("l"), sibling);
                File.CreateSymbolicLink(At("lf"), Path.Combine(sibling, "important.txt"));
                (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "l/important.txt")))).Should().Contain("Access denied");
                (await new MoveFileTool().ExecuteAsync(_workspace, In(("source_path", "lf"), ("destination_path", "moved")))).Should().Contain("Access denied");
                File.Exists(Path.Combine(sibling, "important.txt")).Should().BeTrue();
            }
            finally
            {
                Directory.Delete(sibling, recursive: true);
            }
        }

        // TASK-1101's eighth review: a move that copies follows a link at the destination and writes through it.
        [Fact]
        public async Task A_link_at_the_destination_is_never_written_through()
        {
            File.WriteAllText(Path.Combine(_outside, "conf.txt"), "original");
            WriteFile("a.txt", "payload");
            try { File.CreateSymbolicLink(At("out"), Path.Combine(_outside, "conf.txt")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }

            (await new MoveFileTool().ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", "out"), ("overwrite", true))))
                .Should().Contain("is a link");
            File.ReadAllText(Path.Combine(_outside, "conf.txt")).Should().Be("original");
            File.Exists(At("a.txt")).Should().BeTrue();
        }

        // TASK-1101's tenth review (the user's decision): Windows ignores letter case as every other file tool does, so a
        // path spelled with other case is the same file there; elsewhere it is refused (A_sibling_differing_only_in_case).
        [Fact]
        public async Task An_absolute_path_spelled_with_other_case_follows_the_system()
        {
            WriteFile("a.txt");
            var otherCase = Path.Combine(_workspace.ToUpperInvariant(), "a.txt");
            if (otherCase == At("a.txt")) return;

            var reply = await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", otherCase)));

            if (OperatingSystem.IsWindows())
            {
                reply.Should().Be("OK");
                File.Exists(At("a.txt")).Should().BeFalse();
            }
            else
            {
                // Refused by the shared check (TASK-1106): the workspace's path in other case stays absolute (its review).
                reply.Should().Contain("Access denied");
                File.Exists(At("a.txt")).Should().BeTrue();
            }
        }

        // TASK-1101's ninth review: an unreadable mount table read as "no mounts".
        [Fact]
        public void An_unreadable_mount_table_is_unknown_not_empty()
        {
            var answer = WorkspacePath.MountPointsUnder(_workspace, Path.Combine(_outside, "no-such-mountinfo"));

            if (OperatingSystem.IsWindows()) answer.Should().BeEmpty("a Windows mount point is a reparse point the delete does not enter");
            else answer.Should().BeNull("no readable table is unknown, never none (macOS has none at all)");
        }

        // TASK-1101's eleventh review: a relative link moved to another directory leads somewhere else.
        [Fact]
        public async Task A_relative_link_is_not_moved_where_it_would_lead_outside()
        {
            Directory.CreateDirectory(At("shared"));
            Directory.CreateDirectory(At("sub"));
            try { Directory.CreateSymbolicLink(At("sub", "l"), Path.Combine("..", "shared")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
            var tool = new MoveFileTool();

            (await tool.ExecuteAsync(_workspace, In(("source_path", "sub/l"), ("destination_path", "l")))).Should().Contain("would lead outside");
            (await tool.ExecuteAsync(_workspace, In(("source_path", "sub/l"), ("destination_path", "sub/l2")))).Should().Be("OK", "the same directory leads to the same place");
        }

        // TASK-1101's eleventh review: a space is part of a name on Linux, so the given name wins when it exists.
        [Fact]
        public async Task A_name_with_a_trailing_space_is_taken_as_given_when_it_exists()
        {
            if (OperatingSystem.IsWindows()) return; // Windows drops a trailing space on open
            WriteFile("notes", "keep");
            File.WriteAllText(At("notes "), "drop");

            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "notes ")))).Should().Be("OK");
            File.Exists(At("notes ")).Should().BeFalse();
            File.ReadAllText(At("notes")).Should().Be("keep");
        }

        [Fact]
        public async Task An_ntfs_stream_suffix_does_not_hide_git()
        {
            if (!OperatingSystem.IsWindows()) return;
            WriteFile(".git/config", "c");

            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", ".git::$INDEX_ALLOCATION/config")))).Should().Contain("Access denied");
            File.Exists(At(".git", "config")).Should().BeTrue();
        }

        [Fact]
        public async Task A_failed_recursive_delete_says_it_may_be_partial()
        {
            if (!OperatingSystem.IsWindows()) return; // a read-only file stops a delete only on Windows
            WriteFile("build/a.txt");
            WriteFile("build/z/locked.txt");
            File.SetAttributes(At("build", "z", "locked.txt"), FileAttributes.ReadOnly);
            try
            {
                (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "build"), ("recursive", true))))
                    .Should().Contain("part way").And.Contain("may already be deleted");
            }
            finally
            {
                File.SetAttributes(At("build", "z", "locked.txt"), FileAttributes.Normal);
            }
        }

        [Fact]
        public async Task A_windows_short_name_for_git_is_refused()
        {
            if (!OperatingSystem.IsWindows()) return;
            WriteFile(".git/HEAD", "ref");
            if (!File.Exists(At("GIT~1", "HEAD"))) return; // 8.3 names are off on this volume

            (await new DeleteFileTool().ExecuteAsync(_workspace, In(("path", "GIT~1/HEAD")))).Should().Contain(".git");
            File.Exists(At(".git", "HEAD")).Should().BeTrue();
        }

        [Fact]
        public async Task A_directory_holding_the_workspace_is_refused_inside_an_allowed_path()
        {
            var parent = Path.Combine(_outside, "proj");
            var workspace = Path.Combine(parent, "ws");
            Directory.CreateDirectory(workspace);
            File.WriteAllText(Path.Combine(workspace, "a.txt"), "x");
            var options = new AgentOptions { AllowedExternalPaths = new() { _outside } };

            (await new DeleteFileTool { Options = options }.ExecuteAsync(workspace, In(("path", parent), ("recursive", true))))
                .Should().Contain("holding one");
            (await new MoveFileTool { Options = options }.ExecuteAsync(workspace, In(("source_path", parent), ("destination_path", Path.Combine(_outside, "old")))))
                .Should().Contain("holding one");
            File.Exists(Path.Combine(workspace, "a.txt")).Should().BeTrue();
        }

        [Fact]
        public async Task Move_file_renames_a_file_and_a_directory_creating_the_destination_folders()
        {
            WriteFile("a.txt", "A");
            WriteFile("dir/b.txt", "B");
            var tool = new MoveFileTool();

            (await tool.ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", "new/deep/a2.txt"))))
                .Should().Be("OK");
            File.ReadAllText(At("new", "deep", "a2.txt")).Should().Be("A");
            File.Exists(At("a.txt")).Should().BeFalse();

            (await tool.ExecuteAsync(_workspace, In(("source_path", "dir"), ("destination_path", "dir2")))).Should().Be("OK");
            File.ReadAllText(At("dir2", "b.txt")).Should().Be("B");
        }

        [Fact]
        public async Task Move_file_replaces_an_existing_file_only_with_overwrite_and_never_a_directory()
        {
            WriteFile("a.txt", "new");
            WriteFile("b.txt", "old");
            WriteFile("d/x.txt");
            var tool = new MoveFileTool();

            (await tool.ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", "b.txt"))))
                .Should().StartWith("Error:").And.Contain("overwrite=true");
            File.ReadAllText(At("b.txt")).Should().Be("old");

            (await tool.ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", "d"), ("overwrite", true))))
                .Should().StartWith("Error:").And.Contain("existing directory");

            (await tool.ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", "b.txt"), ("overwrite", true))))
                .Should().Be("OK");
            File.ReadAllText(At("b.txt")).Should().Be("new");
        }

        [Fact]
        public async Task A_case_only_rename_never_replaces_a_different_entry()
        {
            WriteFile("readme.md", "lower");
            var tool = new MoveFileTool();
            if (File.Exists(At("README.md")))
            {
                // Case-insensitive file system: the same file, renamed.
                (await tool.ExecuteAsync(_workspace, In(("source_path", "readme.md"), ("destination_path", "README.md")))).Should().Be("OK");
                Directory.EnumerateFiles(_workspace).Select(Path.GetFileName).Should().Contain("README.md");
                return;
            }
            // Case-sensitive: README.md is another file (TASK-1101's second review: the rename skipped the existence checks).
            WriteFile("README.md", "upper");
            (await tool.ExecuteAsync(_workspace, In(("source_path", "readme.md"), ("destination_path", "README.md"))))
                .Should().Contain("overwrite=true");
            File.ReadAllText(At("README.md")).Should().Be("upper");
        }

        [Fact]
        public async Task Move_file_refuses_a_missing_source_outside_paths_and_git()
        {
            WriteFile("a.txt");
            WriteFile(".git/HEAD");
            var tool = new MoveFileTool();

            (await tool.ExecuteAsync(_workspace, In(("source_path", "gone.txt"), ("destination_path", "b.txt")))).Should().Contain("does not exist");
            (await tool.ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", Path.Combine(_outside, "a.txt")))))
                .Should().Contain("Access denied");
            (await tool.ExecuteAsync(_workspace, In(("source_path", "a.txt"), ("destination_path", ".git/a.txt")))).Should().Contain(".git");
            (await tool.ExecuteAsync(_workspace, In(("source_path", ".git/HEAD"), ("destination_path", "HEAD")))).Should().Contain(".git");

            File.Exists(At("a.txt")).Should().BeTrue();
            File.Exists(Path.Combine(_outside, "a.txt")).Should().BeFalse();
        }

        // ── TASK-1102: run_command's command_line ──

        [Fact]
        public async Task Command_line_runs_through_the_shell_with_a_pipe_and_a_redirection()
        {
            var tool = new RunCommandTool();

            var piped = await tool.ExecuteAsync(_workspace, In(("command_line", "echo hello | sort")));
            piped.Trim().Should().Be("hello");

            (await tool.ExecuteAsync(_workspace, In(("command_line", "echo saved > out.txt")))).Should().NotStartWith("Error");
            File.ReadAllText(At("out.txt")).Trim().Should().Be("saved");
        }

        [Fact]
        public async Task Command_line_reports_a_failing_exit_code()
        {
            var result = await new RunCommandTool().ExecuteAsync(_workspace, In(("command_line", "exit 3")));

            result.Should().StartWith("Error: the command exited with code 3.");
        }

        [Fact]
        public async Task Command_line_and_command_together_or_neither_run_nothing()
        {
            var tool = new RunCommandTool();

            (await tool.ExecuteAsync(_workspace, In(("command_line", "echo a"), ("command", "echo"))))
                .Should().StartWith("Error:").And.Contain("not both");
            (await tool.ExecuteAsync(_workspace, In(("command_line", "echo a"), ("arguments", "b"))))
                .Should().StartWith("Error:").And.Contain("not both");
            (await tool.ExecuteAsync(_workspace, In())).Should().StartWith("Error:").And.Contain("command_line");
        }

        // TASK-1102's merge gate: cmd /c ran only a line's first line and answered success.
        [Fact]
        public async Task A_multi_line_command_line_runs_every_line_or_none()
        {
            var result = await new RunCommandTool().ExecuteAsync(_workspace, In(("command_line", "echo one > a.txt\necho two > b.txt")));

            if (OperatingSystem.IsWindows())
            {
                result.Should().StartWith("Error:").And.Contain("one line");
                File.Exists(At("a.txt")).Should().BeFalse("nothing was run");
            }
            else
            {
                result.Should().NotStartWith("Error");
                File.Exists(At("b.txt")).Should().BeTrue();
            }
        }

        [Fact]
        public void The_shell_request_takes_the_line_as_one_argument()
        {
            var request = RunCommandTool.ShellRequest("a \"b c\" | d");

            if (OperatingSystem.IsWindows())
            {
                request.FileName.Should().Be("cmd.exe");
                request.RawArguments.Should().Be("/d /s /c \"a \"b c\" | d\"", "/s takes what is between the outer quotes literally");
            }
            else
            {
                request.FileName.Should().Be("/bin/sh");
                request.Arguments.Should().Equal("-c", "a \"b c\" | d");
            }
        }

        [Fact]
        public async Task Command_line_goes_through_the_sandbox()
        {
            var sandbox = new RecordingSandbox();
            await new RunCommandTool(sandbox).ExecuteAsync(_workspace, In(("command_line", "echo x")));

            sandbox.Seen.Should().ContainSingle().Which.FileName.Should().Be(OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh");
        }

        private sealed class RecordingSandbox : ICommandSandbox
        {
            public List<Birko.Helpers.ProcessRunRequest> Seen { get; } = new();
            public Birko.Helpers.ProcessRunRequest Prepare(Birko.Helpers.ProcessRunRequest request)
            {
                Seen.Add(request);
                return request;
            }
        }

        // ── TASK-1103: edit_file's miss reply and line endings ──

        [Fact]
        public async Task A_miss_shows_the_closest_lines_not_the_file_head()
        {
            var lines = Enumerable.Range(1, 5_000).Select(i => $"    var value{i} = Compute({i});").ToList();
            lines[4_000] = "    var target = Compute(42, mode: Fast);";
            WriteFile("big.cs", string.Join("\n", lines));
            var tool = new EditFileTool { Options = new AgentOptions() };

            var reply = await tool.ExecuteAsync(_workspace, In(("file_path", "big.cs"),
                ("old_text", "var target = Compute(42, mode: Slow);"), ("new_text", "x")));

            reply.Should().StartWith("Error: old_text not found").And.Contain("4001: ").And.Contain("mode: Fast");
            reply.Should().NotContain("value1 ", "the file's head is not the answer");
            reply.Length.Should().BeLessThan(5_000, "the 8,000-character head is gone");
        }

        [Fact]
        public async Task A_miss_that_differs_only_in_indentation_says_so()
        {
            WriteFile("a.cs", "class A\n{\n    void M()\n    {\n    }\n}\n");

            var reply = await new EditFileTool().ExecuteAsync(_workspace, In(("file_path", "a.cs"),
                ("old_text", "void M()\n{\n}"), ("new_text", "x")));

            reply.Should().Contain("indentation").And.Contain("3:     void M()");
        }

        [Fact]
        public async Task A_miss_with_nothing_alike_says_so_without_lines()
        {
            WriteFile("a.txt", "alpha\nbeta\n");

            var reply = await new EditFileTool().ExecuteAsync(_workspace, In(("file_path", "a.txt"),
                ("old_text", "zzzzqqqq"), ("new_text", "x")));

            reply.Should().Contain("No line in the file resembles it").And.NotContain("```");
        }

        [Fact]
        public async Task A_miss_stays_within_a_small_result_cap()
        {
            WriteFile("a.txt", string.Join("\n", Enumerable.Range(0, 200).Select(i => new string('x', 50) + i)));

            var reply = await new EditFileTool { Options = new AgentOptions { MaxToolResultCharacters = 1_000 } }
                .ExecuteAsync(_workspace, In(("file_path", "a.txt"), ("old_text", string.Join("\n", Enumerable.Range(0, 40).Select(i => new string('x', 50) + i + "y"))), ("new_text", "x")));

            reply.Length.Should().BeLessThanOrEqualTo(1_000);
        }

        [Fact]
        public async Task An_old_text_with_LF_is_applied_to_a_CRLF_file_in_the_file_s_line_ending()
        {
            WriteFile("w.cs", "a\r\nb\r\nc\r\n");

            var reply = await new EditFileTool().ExecuteAsync(_workspace, In(("file_path", "w.cs"),
                ("old_text", "a\nb"), ("new_text", "a\nB\nB2")));

            reply.Should().StartWith("OK").And.Contain("CRLF");
            File.ReadAllText(At("w.cs")).Should().Be("a\r\nB\r\nB2\r\nc\r\n");
        }

        [Fact]
        public async Task An_old_text_with_CRLF_is_applied_to_an_LF_file()
        {
            WriteFile("u.cs", "a\nb\nc\n");

            (await new EditFileTool().ExecuteAsync(_workspace, In(("file_path", "u.cs"), ("old_text", "b\r\nc"), ("new_text", "C"))))
                .Should().StartWith("OK");
            File.ReadAllText(At("u.cs")).Should().Be("a\nC\n");
        }

        [Fact]
        public async Task A_line_ending_match_found_twice_is_refused()
        {
            WriteFile("t.cs", "a\r\nb\r\na\r\nb\r\n");

            (await new EditFileTool().ExecuteAsync(_workspace, In(("file_path", "t.cs"), ("old_text", "a\nb"), ("new_text", "x"))))
                .Should().Contain("appears 2 times");
            File.ReadAllText(At("t.cs")).Should().Be("a\r\nb\r\na\r\nb\r\n");
        }
    }
}
