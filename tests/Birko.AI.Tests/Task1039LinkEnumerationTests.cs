using Birko.AI;
using Birko.AI.Tools;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1039 (CR-H148): <c>search_code</c> and <c>list_files</c> checked only the directory they were given, then read
    /// and listed whatever the recursive enumeration yielded, so a file link or a directory link inside the workspace
    /// pointing outside it leaked through them after TASK-1038 had closed <c>read_file</c>.
    /// </summary>
    /// <remarks>
    /// Directory links are junctions on Windows (no privilege needed) and symlinks elsewhere; a file link is a symlink only,
    /// which this Windows machine cannot create without admin, so the Linux run covers it and a test that cannot create its
    /// link says so in its output. Links are removed before the tree, without recursing into their targets.
    /// </remarks>
    public sealed class Task1039LinkEnumerationTests : IDisposable
    {
        private const string Secret = "TOP-SECRET-1039";
        private readonly ITestOutputHelper _output;
        private readonly string _root = Directory.CreateTempSubdirectory("birko_t1039_").FullName;
        private readonly string _work;
        private readonly string _outside;
        private readonly List<string> _links = new();

        public Task1039LinkEnumerationTests(ITestOutputHelper output)
        {
            _output = output;
            _work = Directory.CreateDirectory(Path.Combine(_root, "work")).FullName;
            _outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
            File.WriteAllText(Path.Combine(_outside, "secret.txt"), Secret);
            Directory.CreateDirectory(Path.Combine(_work, "inner"));
            File.WriteAllText(Path.Combine(_work, "inner", "own.txt"), "own " + Secret.ToLowerInvariant());
        }

        public void Dispose()
        {
            foreach (var link in _links)
            {
                try
                {
                    if (File.Exists(link) && !Directory.Exists(link)) File.Delete(link);
                    else Directory.Delete(link, recursive: false);
                }
                catch { /* best effort; never recurse into a target */ }
            }
            Directory.Delete(_root, recursive: true);
        }

        private string? DirectoryLink(string at, string target)
        {
            if (OperatingSystem.IsWindows())
            {
                var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{at}\" \"{target}\" >NUL")
                {
                    RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
                };
                using var p = System.Diagnostics.Process.Start(psi)!;
                var error = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new InvalidOperationException("mklink /J failed: " + error);
                _links.Add(at);
                return at;
            }
            Directory.CreateSymbolicLink(at, target);
            _links.Add(at);
            return at;
        }

        private string? FileLink(string at, string target)
        {
            try
            {
                File.CreateSymbolicLink(at, target);
                _links.Add(at);
                return at;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                _output.WriteLine($"NOT RUN here: cannot create a file symlink ({ex.Message}); the Linux run covers it.");
                return null;
            }
        }

        private Task<string> Search(string query = "secret", AgentOptions? options = null, string? directory = null)
        {
            var input = new Dictionary<string, object> { ["query"] = query };
            if (directory != null) input["directory"] = directory;
            return new SearchCodeTool { Options = options }.ExecuteAsync(_work, input);
        }

        private Task<string> List(bool recursive = true, AgentOptions? options = null)
            => new ListFilesTool { Options = options }.ExecuteAsync(_work, new() { ["recursive"] = recursive });

        [Fact]
        public async Task search_code_does_not_descend_into_a_directory_link_pointing_outside()
        {
            DirectoryLink(Path.Combine(_work, "escape"), _outside);

            var result = await Search();

            result.Should().NotContain(Secret, "the link's target is outside the workspace");
            result.Should().Contain("own.txt", "the workspace's own files are still searched");
        }

        [Fact]
        public async Task list_files_does_not_list_through_a_directory_link_pointing_outside()
        {
            DirectoryLink(Path.Combine(_work, "escape"), _outside);

            var result = await List();

            result.Should().NotContain("secret.txt");
            result.Should().Contain("own.txt");
        }

        [Fact]
        public async Task search_code_does_not_read_a_file_link_pointing_outside()
        {
            if (FileLink(Path.Combine(_work, "inner", "passwd.txt"), Path.Combine(_outside, "secret.txt")) == null) return;

            var result = await Search();

            result.Should().NotContain(Secret);
            result.Should().NotContain("passwd.txt");
        }

        [Fact]
        public async Task list_files_does_not_list_a_file_link_pointing_outside()
        {
            if (FileLink(Path.Combine(_work, "passwd.txt"), Path.Combine(_outside, "secret.txt")) == null) return;

            (await List(recursive: false)).Should().NotContain("passwd.txt");
            (await List(recursive: true)).Should().NotContain("passwd.txt");
        }

        [Fact]
        public async Task A_link_pointing_inside_the_workspace_is_still_followed()
        {
            var target = Directory.CreateDirectory(Path.Combine(_work, "elsewhere")).FullName;
            File.WriteAllText(Path.Combine(target, "deep.txt"), "a secret kept inside");
            DirectoryLink(Path.Combine(_work, "alias"), target);
            var fileLink = FileLink(Path.Combine(_work, "alias-file.txt"), Path.Combine(target, "deep.txt"));

            var search = await Search();
            var list = await List();

            search.Should().Contain(Path.Combine("alias", "deep.txt"));
            list.Should().Contain(Path.Combine("alias", "deep.txt"));
            if (fileLink != null)
            {
                search.Should().Contain("alias-file.txt");
                list.Should().Contain("alias-file.txt");
            }
        }

        [Fact]
        public async Task A_directory_reached_through_a_link_is_still_listed_under_its_own_name()
        {
            // "alias" sorts before "elsewhere", so a walk that remembered every resolved directory would meet the link
            // first and then skip the real directory as already seen.
            var target = Directory.CreateDirectory(Path.Combine(_work, "elsewhere")).FullName;
            File.WriteAllText(Path.Combine(target, "deep.txt"), "a secret kept inside");
            DirectoryLink(Path.Combine(_work, "alias"), target);

            var list = await List();

            list.Should().Contain(Path.Combine("elsewhere", "deep.txt"));
            list.Should().Contain(Path.Combine("alias", "deep.txt"));
        }

        [Fact]
        public async Task A_link_into_an_allowed_external_root_is_followed()
        {
            DirectoryLink(Path.Combine(_work, "shared"), _outside);
            var options = new AgentOptions { AllowedExternalPaths = [_outside] };

            (await Search(options: options)).Should().Contain(Secret);
            (await List(options: options)).Should().Contain(Path.Combine("shared", "secret.txt"));
        }

        [Fact]
        public async Task A_link_back_to_an_ancestor_does_not_loop()
        {
            DirectoryLink(Path.Combine(_work, "inner", "up"), _work);

            // The tools run synchronously, so a cycle would hang the caller: run them off the test thread.
            var search = Task.Run(() => Search());
            var list = Task.Run(() => List());
            var timeout = Task.Delay(TimeSpan.FromSeconds(30));

            (await Task.WhenAny(Task.WhenAll(search, list), timeout)).Should().NotBeSameAs(timeout,
                "a link to an ancestor is a cycle and is not walked again");
            (await list).Should().Contain("own.txt");
            (await search).Split('\n').Count(l => l.Contains("own.txt")).Should().Be(1, "each file is read once");
        }

        [Fact]
        public async Task search_code_searching_a_linked_directory_pointing_outside_is_refused()
        {
            DirectoryLink(Path.Combine(_work, "escape"), _outside);

            var result = await Search(directory: "escape");

            result.Should().StartWith("Error: Access denied");
        }
    }
}
