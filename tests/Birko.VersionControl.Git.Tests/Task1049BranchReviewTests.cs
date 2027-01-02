using Birko.Helpers;
using Birko.VersionControl.Git;
using Birko.VersionControl.Git.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.VersionControl.Git.Tests;

/// <summary>
/// TASK-1049 — the branch review queries DraCode's Git tab needs (<see cref="GitService.ListBranchesAsync"/>,
/// <see cref="GitService.GetBranchFilesAsync"/>), and <see cref="GitMergeTool"/>'s after-merge hook, against a temporary
/// repository per test.
/// </summary>
public sealed class Task1049BranchReviewTests : IDisposable
{
    private readonly string _repo = Directory.CreateTempSubdirectory("birko_git1049_").FullName;
    private readonly GitService _git = new(new GitServiceOptions { AuthorName = "Birko Test", AuthorEmail = "test@birko.local" });

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_repo, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        TestTempDirectory.Delete(_repo);
    }

    private async Task Commit(string message, params (string File, string? Content)[] changes)
    {
        foreach (var (file, content) in changes)
        {
            var full = Path.Combine(_repo, file);
            if (content == null) File.Delete(full);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                await File.WriteAllTextAsync(full, content);
            }
        }
        await _git.StageAllAsync(_repo);
        (await _git.CommitAsync(_repo, message)).Should().Be(CommitOutcome.Committed);
    }

    private async Task<string> Raw(params string[] args)
        => (await ProcessRunner.RunAsync(new ProcessRunRequest("git", args) { WorkingDirectory = _repo })).StandardOutput.Trim();

    private static string Lines(int count, string tag) => string.Concat(Enumerable.Range(1, count).Select(i => $"{tag} line {i}\n"));

    private async Task Initialized()
    {
        await _git.InitAsync(_repo);
        await Commit("initial", ("README.md", "base\n"), ("keep.txt", Lines(20, "keep")), ("gone.txt", "to delete\n"));
    }

    // ── ListBranchesAsync ──

    [Fact]
    public async Task Branches_other_than_the_base_come_with_their_distance_and_last_commit()
    {
        await Initialized();
        await _git.CreateBranchAsync(_repo, "feature/ahead");
        await _git.CheckoutAsync(_repo, "feature/ahead");
        await Commit("one", ("a.txt", "a\n"));
        await Commit("two | with a pipe", ("a.txt", "a2\n"));
        await _git.CheckoutAsync(_repo, "main");
        await _git.CreateBranchAsync(_repo, "feature/behind");
        await Commit("main moves on", ("README.md", "base 2\n"));
        await _git.CheckoutAsync(_repo, "feature/behind");
        await Commit("behind's own", ("b.txt", "b\n"));
        await _git.CheckoutAsync(_repo, "main");

        var branches = await _git.ListBranchesAsync(_repo);

        branches.Select(b => b.Name).Should().BeEquivalentTo(["feature/ahead", "feature/behind"], "the base itself is not listed");
        var ahead = branches.Single(b => b.Name == "feature/ahead");
        (ahead.Ahead, ahead.Behind).Should().Be((2, 1), "main moved on once after it branched");
        ahead.LastCommitSubject.Should().Be("two | with a pipe");
        ahead.LastCommitSha.Should().Be(await Raw("rev-parse", "feature/ahead"));
        var behind = branches.Single(b => b.Name == "feature/behind");
        (behind.Ahead, behind.Behind).Should().Be((1, 1), "it also branched before main moved on");
        branches.Should().BeInDescendingOrder(b => b.LastCommitDate, "newest commit first");
    }

    [Fact]
    public async Task Branches_against_another_base_and_outside_a_repository()
    {
        await Initialized();
        await _git.CreateBranchAsync(_repo, "develop");
        await _git.CheckoutAsync(_repo, "develop");
        await Commit("dev", ("d.txt", "d\n"));
        await _git.CheckoutAsync(_repo, "main");

        var fromDevelop = await _git.ListBranchesAsync(_repo, "develop");
        fromDevelop.Should().ContainSingle().Which.Should().Match<GitBranchSummary>(b => b.Name == "main" && b.Ahead == 0 && b.Behind == 1);

        var outside = Directory.CreateTempSubdirectory("birko_git1049_none_").FullName;
        try { (await _git.ListBranchesAsync(outside)).Should().BeEmpty(); }
        finally { Directory.Delete(outside, true); }
    }

    // ── GetBranchFilesAsync ──

    private async Task BranchWithEveryKindOfChange()
    {
        await Initialized();
        await _git.CreateBranchAsync(_repo, "feature/review");
        await _git.CheckoutAsync(_repo, "feature/review");
        await File.WriteAllBytesAsync(Path.Combine(_repo, "image.bin"), [0, 1, 2, 0, 255, 0]);
        await Commit("every kind",
            ("README.md", "base\nmore\n"),
            ("new file.txt", "added\nlines\n"),
            ("gone.txt", null));
        File.Move(Path.Combine(_repo, "keep.txt"), Path.Combine(_repo, "docs", "kept.txt").Also(p => Directory.CreateDirectory(Path.GetDirectoryName(p)!)));
        await Commit("rename", ("docs/kept.txt", Lines(20, "keep")));
        await _git.CheckoutAsync(_repo, "main");
    }

    [Fact]
    public async Task Each_file_comes_with_its_status_counts_and_own_patch()
    {
        await BranchWithEveryKindOfChange();

        var result = await _git.GetBranchFilesAsync(_repo, "feature/review");

        result.Should().NotBeNull();
        result!.Branch.Should().Be("feature/review");
        result.Base.Should().Be("main");
        result.Truncated.Should().BeFalse();
        var files = result.Files.ToDictionary(f => f.Path);
        files.Keys.Should().BeEquivalentTo(["README.md", "new file.txt", "gone.txt", "docs/kept.txt", "image.bin"]);

        files["README.md"].Should().Match<GitBranchFileChange>(f => f.Status == GitFileChangeStatus.Modified && f.Added == 1 && f.Deleted == 0);
        files["README.md"].Patch.Should().StartWith("diff --git a/README.md b/README.md").And.Contain("+more");
        files["new file.txt"].Should().Match<GitBranchFileChange>(f => f.Status == GitFileChangeStatus.Added && f.Added == 2);
        files["new file.txt"].Patch.Should().Contain("+added").And.NotContain("README", "each file carries only its own part of the diff");
        files["gone.txt"].Should().Match<GitBranchFileChange>(f => f.Status == GitFileChangeStatus.Deleted && f.Deleted == 1);
        files["docs/kept.txt"].Should().Match<GitBranchFileChange>(f => f.Status == GitFileChangeStatus.Renamed && f.OldPath == "keep.txt");
        files["image.bin"].Should().Match<GitBranchFileChange>(f => f.Binary && f.Added == 0 && f.Deleted == 0 && f.Status == GitFileChangeStatus.Added);
    }

    [Fact]
    public async Task A_long_patch_is_cut_and_past_the_total_cap_later_files_carry_none()
    {
        await Initialized();
        await _git.CreateBranchAsync(_repo, "feature/big");
        await _git.CheckoutAsync(_repo, "feature/big");
        await Commit("big", ("a.txt", Lines(200, "a")), ("b.txt", Lines(200, "b")), ("c.txt", "small\n"));
        await _git.CheckoutAsync(_repo, "main");

        var perFile = await _git.GetBranchFilesAsync(_repo, "feature/big", maxFilePatchChars: 300);
        perFile!.Files.Single(f => f.Path == "a.txt").Should().Match<GitBranchFileChange>(f => f.Patch.Length == 300 && f.Truncated);
        perFile.Files.Single(f => f.Path == "c.txt").Truncated.Should().BeFalse();
        perFile.Truncated.Should().BeTrue();

        var total = await _git.GetBranchFilesAsync(_repo, "feature/big", maxFilePatchChars: 100_000, maxTotalPatchChars: 4000);
        total!.Files[0].Patch.Should().NotBeEmpty("the first file fits");
        total.Files.Skip(1).Where(f => f.Truncated).Should().OnlyContain(f => f.Patch.Length == 0);
        total.Files.Sum(f => f.Patch.Length).Should().BeLessThanOrEqualTo(4000);
        total.Truncated.Should().BeTrue();
        total.Files.Single(f => f.Path == "b.txt").Added.Should().Be(200, "the counts are kept when the patch is left out");
    }

    [Fact]
    public async Task An_unknown_branch_is_null_and_an_option_like_name_never_reaches_git()
    {
        await Initialized();

        (await _git.GetBranchFilesAsync(_repo, "no-such-branch")).Should().BeNull();
        await FluentActions.Awaiting(() => _git.GetBranchFilesAsync(_repo, "--output=/tmp/x")).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => _git.ListBranchesAsync(_repo, "-x")).Should().ThrowAsync<ArgumentException>();
    }

    // ── GitMergeTool's after-merge hook ──

    private async Task<(string Path, Dictionary<string, object> Input)> MergeableBranch(string name)
    {
        await Initialized();
        await _git.CreateBranchAsync(_repo, name);
        await _git.CheckoutAsync(_repo, name);
        await Commit("work", ("w.txt", "w\n"));
        await _git.CheckoutAsync(_repo, "main");
        return (_repo, new Dictionary<string, object> { ["branch_name"] = name, ["project_name"] = "demo" });
    }

    [Fact]
    public async Task The_hook_runs_after_a_merge_and_its_note_is_appended()
    {
        var (path, input) = await MergeableBranch("feature/hooked");
        GitMerged? seen = null;
        var tool = new GitMergeTool(_git, _ => path, (merged, _) => { seen = merged; return Task.FromResult<string?>("Changelog updated."); });

        var reply = await tool.ExecuteAsync("", input);

        reply.Should().StartWith("Merged feature/hooked into main").And.EndWith("\nChangelog updated.");
        seen.Should().NotBeNull();
        seen!.Project.Should().Be("demo");
        seen.Branch.Should().Be("feature/hooked");
        seen.Target.Should().Be("main");
        seen.MergeCommitSha.Should().Be(await Raw("rev-parse", "main"));
        seen.RepositoryPath.Should().Be(path);
    }

    [Fact]
    public async Task The_hook_is_not_called_on_a_conflict()
    {
        await Initialized();
        await _git.CreateBranchAsync(_repo, "feature/clash");
        await _git.CheckoutAsync(_repo, "feature/clash");
        await Commit("theirs", ("README.md", "branch side\n"));
        await _git.CheckoutAsync(_repo, "main");
        await Commit("ours", ("README.md", "main side\n"));
        var called = false;
        var tool = new GitMergeTool(_git, _ => _repo, (_, _) => { called = true; return Task.FromResult<string?>(null); });

        var reply = await tool.ExecuteAsync("", new() { ["branch_name"] = "feature/clash", ["project_name"] = "demo" });

        reply.Should().StartWith("Not merged");
        called.Should().BeFalse();
    }

    [Fact]
    public async Task A_throwing_hook_does_not_hide_that_the_merge_happened()
    {
        var (path, input) = await MergeableBranch("feature/oops");
        var tool = new GitMergeTool(_git, _ => path, (_, _) => throw new IOException("CHANGELOG.md is locked"));

        var reply = await tool.ExecuteAsync("", input);

        reply.Should().StartWith("Merged feature/oops into main").And.Contain("The after-merge step failed: CHANGELOG.md is locked");
        (await Raw("log", "-1", "--format=%s", "main")).Should().StartWith("Merge branch 'feature/oops'");
    }

    [Fact]
    public async Task A_null_note_leaves_the_reply_as_it_was()
    {
        var (path, input) = await MergeableBranch("feature/quiet");
        var tool = new GitMergeTool(_git, _ => path, (_, _) => Task.FromResult<string?>(null));

        (await tool.ExecuteAsync("", input)).Should().MatchRegex("^Merged feature/quiet into main: [0-9a-f]{8}$");
    }

    /// <summary>
    /// TASK-1193 (reported by the DraCode session, reproduced): with a branch other than the target checked out, the merge
    /// landed and then <c>git branch -d</c>, judged against the checked-out branch, refused the merged branch. The tool
    /// answered "Error" for a merge that had succeeded, kept the branch and skipped the after-merge step.
    /// </summary>
    [Fact]
    public async Task Delete_branch_works_while_another_branch_is_checked_out()
    {
        var (path, input) = await MergeableBranch("feature/elsewhere");
        await _git.CreateBranchAsync(_repo, "other");
        await _git.CheckoutAsync(_repo, "other");
        input["delete_branch"] = true;
        var called = false;
        var tool = new GitMergeTool(_git, _ => path, (_, _) => { called = true; return Task.FromResult<string?>(null); });

        var reply = await tool.ExecuteAsync("", input);

        reply.Should().StartWith("Merged feature/elsewhere into main").And.Contain("Deleted feature/elsewhere.");
        called.Should().BeTrue("the after-merge step runs once the merge has landed");
        (await Raw("branch", "--format=%(refname:short)")).Split('\n').Should().NotContain("feature/elsewhere");
        (await Raw("branch", "--show-current")).Should().Be("other");
    }

    /// <summary>TASK-1193: a delete git refuses (the branch is checked out in another worktree) is reported beside the
    /// merge, which stands, and the after-merge step still runs.</summary>
    [Fact]
    public async Task A_branch_that_cannot_be_deleted_is_reported_and_the_merge_and_hook_stand()
    {
        var (path, input) = await MergeableBranch("feature/held");
        var held = Path.Combine(Path.GetTempPath(), "birko_git1193_" + Guid.NewGuid().ToString("N"));
        await Raw("worktree", "add", held, "feature/held");
        try
        {
            input["delete_branch"] = true;
            var called = false;
            var tool = new GitMergeTool(_git, _ => path, (_, _) => { called = true; return Task.FromResult<string?>(null); });

            var reply = await tool.ExecuteAsync("", input);

            reply.Should().StartWith("Merged feature/held into main").And.Contain("The branch feature/held was not deleted");
            called.Should().BeTrue();
            (await Raw("branch", "--contains", "feature/held")).Should().Contain("main");
        }
        finally
        {
            await Raw("worktree", "remove", "--force", held);
        }
    }
}

internal static class TestExtensions
{
    public static T Also<T>(this T value, Action<T> action) { action(value); return value; }
}
