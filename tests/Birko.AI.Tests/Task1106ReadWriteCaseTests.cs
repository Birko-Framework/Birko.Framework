using Birko.AI.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1106: the shared check ignored letter case, so on Linux <c>read_file</c> and <c>write_file</c> reached a sibling
    /// directory whose name differs from the workspace only in case. Exact case off Windows now (the user's decision).
    /// </summary>
    public class Task1106ReadWriteCaseTests : IDisposable
    {
        private readonly string _parent = Path.Combine(Path.GetTempPath(), "birko-task1106-" + Guid.NewGuid().ToString("N"));
        private readonly string _workspace;
        private readonly string _sibling;

        public Task1106ReadWriteCaseTests()
        {
            _workspace = Directory.CreateDirectory(Path.Combine(_parent, "ws")).FullName;
            _sibling = Path.Combine(_parent, "WS");
        }

        public void Dispose()
        {
            try { Directory.Delete(_parent, recursive: true); } catch (IOException) { }
        }

        [Fact]
        public async Task Read_and_write_refuse_a_sibling_differing_only_in_case()
        {
            if (Directory.Exists(_sibling)) return; // a case-insensitive file system: 'WS' is the workspace itself
            Directory.CreateDirectory(_sibling);
            File.WriteAllText(Path.Combine(_sibling, "secret.txt"), "secret");

            (await new ReadFileTool().ExecuteAsync(_workspace, new() { ["file_path"] = Path.Combine(_sibling, "secret.txt") }))
                .Should().Contain("Access denied").And.NotContain("secret\n");
            (await new WriteFileTool().ExecuteAsync(_workspace, new() { ["file_path"] = Path.Combine(_sibling, "planted.txt"), ["content"] = "x" }))
                .Should().Contain("Access denied");
            File.Exists(Path.Combine(_sibling, "planted.txt")).Should().BeFalse();
        }

        // Second review: the workspace's own path in other case was read as workspace-relative off Windows, and write_file
        // created a nested tree and answered OK.
        [Fact]
        public async Task The_workspace_path_in_other_case_is_refused_not_nested()
        {
            if (OperatingSystem.IsWindows()) return;
            var upper = _workspace.ToUpperInvariant();
            if (Directory.Exists(upper)) return; // a case-insensitive file system: it is the workspace

            var reply = await new WriteFileTool().ExecuteAsync(_workspace, new() { ["file_path"] = Path.Combine(upper, "a.txt"), ["content"] = "x" });

            reply.Should().Contain("Access denied");
            Directory.EnumerateFileSystemEntries(_workspace).Should().BeEmpty("no nested tree was created");
        }

        // Third review: with a top-level workspace '/app', '/App/x' meaning its 'App' folder was refused. '/tmp' is a
        // top-level directory on Linux, so it stands in for '/app', with a 'TMP' folder in it.
        [Fact]
        public async Task A_workspace_folder_named_like_the_workspace_in_other_case_is_still_reachable()
        {
            if (!OperatingSystem.IsLinux() || !Directory.Exists("/tmp") || Directory.Exists("/TMP") || Directory.Exists("/tmp/TMP")) return;
            Directory.CreateDirectory("/tmp/TMP");
            try
            {
                var name = "task1106-" + Guid.NewGuid().ToString("N") + ".cs";
                File.WriteAllText(Path.Combine("/tmp/TMP", name), "code");

                var reply = await new ReadFileTool().ExecuteAsync("/tmp", new() { ["file_path"] = "/TMP/" + name });

                reply.Should().Be("code", "'TMP' is a folder in the workspace '/tmp', so '/TMP/…' is that folder");
            }
            finally
            {
                Directory.Delete("/tmp/TMP", recursive: true);
            }
        }

        // The guards ask the disk whether a spelling in other case is the same entry (TASK-1106): on a case-insensitive
        // volume '/p/WS' is the root '/p/ws' and is refused as one; on a case-sensitive one it is another path.
        [Fact]
        public void The_root_spelled_in_other_case_is_the_root_exactly_where_the_volume_folds_case()
        {
            var otherCase = Path.Combine(_parent, "WS");
            var folds = Directory.Exists(otherCase);

            var refused = WorkspacePath.RefuseDestructive(_workspace, otherCase, new[] { _parent });

            if (folds) refused.Should().Contain("Access denied");
            else refused.Should().BeNull("'WS' is not the workspace here; it is an ordinary path inside the allowed folder");
        }

        [Fact]
        public void A_mount_point_spelled_in_other_case_is_found_exactly_where_it_is_the_same_place()
        {
            if (!OperatingSystem.IsLinux()) return;
            Directory.CreateDirectory(Path.Combine(_parent, "data"));
            var table = Path.Combine(_parent, "mountinfo");
            File.WriteAllText(table, $"36 35 98:0 /data {Path.Combine(_parent, "Data")} rw,noatime master:1 - ext3 /dev/root rw\n");
            var folds = Directory.Exists(Path.Combine(_parent, "Data"));

            WorkspacePath.MountPointsUnder(Path.Combine(_parent, "data"), table).Should().HaveCount(folds ? 1 : 0);
        }

        // Review: removing the exact-case check also dropped "the path as written sits under a root".
        [Fact]
        public async Task A_path_through_an_outside_link_into_the_workspace_is_refused()
        {
            Directory.CreateDirectory(Path.Combine(_workspace, "sub"));
            File.WriteAllText(Path.Combine(_workspace, "sub", "file.txt"), "x");
            var outsideLink = Path.Combine(_parent, "ln");
            try { Directory.CreateSymbolicLink(outsideLink, Path.Combine(_workspace, "sub")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }

            (await new DeleteFileTool().ExecuteAsync(_workspace, new() { ["path"] = Path.Combine(outsideLink, "file.txt") }))
                .Should().Contain("Access denied");
            File.Exists(Path.Combine(_workspace, "sub", "file.txt")).Should().BeTrue();
        }

        // Review: a moved link's target was judged only by where it resolves (through an outside link it passed), and its
        // '..' was collapsed before links were followed, which Linux does the other way round.
        [Fact]
        public async Task A_moved_link_is_judged_by_its_text_and_by_where_linux_resolves_it()
        {
            if (OperatingSystem.IsWindows()) return;
            var outsideLink = Path.Combine(_parent, "ln");
            Directory.CreateSymbolicLink(outsideLink, _workspace);
            Directory.CreateDirectory(Path.Combine(_workspace, "d"));
            File.CreateSymbolicLink(Path.Combine(_workspace, "viaOutside"), Path.Combine(outsideLink, "x"));

            var deep = Directory.CreateDirectory(Path.Combine(_parent, "out", "a", "b")).FullName;
            File.WriteAllText(Path.Combine(_parent, "out", "secret"), "s");
            Directory.CreateSymbolicLink(Path.Combine(_workspace, "d", "inner"), deep);
            File.CreateSymbolicLink(Path.Combine(_workspace, "dotdot"), "inner/../../secret");
            var tool = new MoveFileTool();

            (await tool.ExecuteAsync(_workspace, new() { ["source_path"] = "viaOutside", ["destination_path"] = "moved1" }))
                .Should().Contain("Access denied");
            (await tool.ExecuteAsync(_workspace, new() { ["source_path"] = "dotdot", ["destination_path"] = "d/dotdot" }))
                .Should().Contain("Access denied", "from ws/d, 'inner/../../secret' leads to out/secret, outside");
        }
    }
}
