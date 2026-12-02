using Birko.Helpers;
using Birko.VersionControl.Git;
using Birko.VersionControl.Git.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.VersionControl.Git.Tests;

/// <summary>
/// TASK-1051 — <see cref="GitServiceOptions.MergeWithLocalChanges"/>: a merge with uncommitted changes in the working tree,
/// judged by git. For DraCode, whose project folder is the repository and always holds changing tracked files, so the
/// strict default refused nearly every merge.
/// </summary>
public sealed class Task1051MergeWithLocalChangesTests : IDisposable
{
    private readonly string _repo = Directory.CreateTempSubdirectory("birko_git1051_").FullName;
    private static readonly GitServiceOptions Strict = new() { AuthorName = "Birko Test", AuthorEmail = "test@birko.local" };
    private readonly GitService _strict = new(Strict);
    private readonly GitService _lenient = new(new GitServiceOptions
    {
        AuthorName = "Birko Test", AuthorEmail = "test@birko.local", MergeWithLocalChanges = true,
    });

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_repo, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        TestTempDirectory.Delete(_repo);
    }

    private string P(string file) => Path.Combine(_repo, file);

    private async Task Commit(string message, params (string File, string Content)[] changes)
    {
        foreach (var (file, content) in changes) await File.WriteAllTextAsync(P(file), content);
        await _strict.StageAllAsync(_repo);
        (await _strict.CommitAsync(_repo, message)).Should().Be(CommitOutcome.Committed);
    }

    private async Task<string> Raw(params string[] args)
        => (await ProcessRunner.RunAsync(new ProcessRunRequest("git", args) { WorkingDirectory = _repo })).StandardOutput.Trim();

    /// <summary>main with spec.json and code.txt; feature/x changes feature.txt only.</summary>
    private async Task RepoWithFeature()
    {
        await _strict.InitAsync(_repo);
        await Commit("initial", ("spec.json", "{ \"v\": 1 }\n"), ("code.txt", "code\n"));
        await _strict.CreateBranchAsync(_repo, "feature/x");
        await _strict.CheckoutAsync(_repo, "feature/x");
        await Commit("feature", ("feature.txt", "new\n"), ("code.txt", "code changed on the branch\n"));
        await _strict.CheckoutAsync(_repo, "main");
    }

    [Fact]
    public async Task The_default_still_refuses_a_dirty_working_tree()
    {
        await RepoWithFeature();
        await File.WriteAllTextAsync(P("spec.json"), "{ \"v\": 2 }\n");

        await FluentActions.Awaiting(() => _strict.MergeAsync(_repo, "feature/x")).Should().ThrowAsync<InvalidOperationException>();
        (await Raw("log", "-1", "--format=%s", "main")).Should().Be("initial");
    }

    [Fact]
    public async Task With_the_opt_in_an_unrelated_local_change_survives_the_merge()
    {
        await RepoWithFeature();
        await File.WriteAllTextAsync(P("spec.json"), "{ \"v\": 2 }\n");

        var result = await _lenient.MergeAsync(_repo, "feature/x");

        result.Merged.Should().BeTrue("DraCode's repro: spec.json is untouched by the branch");
        (await Raw("log", "-1", "--format=%s", "main")).Should().StartWith("Merge branch 'feature/x'");
        File.Exists(P("feature.txt")).Should().BeTrue();
        (await File.ReadAllTextAsync(P("spec.json"))).Replace("\r", "").Should().Be("{ \"v\": 2 }\n", "the local change is left as it was");
        (await Raw("status", "--porcelain")).Should().Be("M spec.json", "still modified, not committed or staged");
    }

    [Fact]
    public async Task With_the_opt_in_a_local_change_the_merge_would_overwrite_is_refused_and_nothing_changes()
    {
        await RepoWithFeature();
        await File.WriteAllTextAsync(P("code.txt"), "my local edit\n");
        var head = await Raw("rev-parse", "HEAD");

        await FluentActions.Awaiting(() => _lenient.MergeAsync(_repo, "feature/x")).Should().ThrowAsync<GitCommandException>()
            .WithMessage("*overwritten*");

        (await Raw("rev-parse", "HEAD")).Should().Be(head, "no merge commit");
        // Compared without CR: with core.autocrlf=true (as on Windows), git itself rewrites the refused file's line endings
        // (measured with a bare git merge; Birko runs no abort, since no merge started). The text is kept.
        (await File.ReadAllTextAsync(P("code.txt"))).Replace("\r", "").Should().Be("my local edit\n");
        (await Raw("rev-parse", "-q", "--verify", "MERGE_HEAD")).Should().BeEmpty("no merge was left in progress");
        (await _strict.GetCurrentBranchAsync(_repo)).Should().Be("main");
    }

    [Fact]
    public async Task With_the_opt_in_a_checkout_of_the_target_that_would_overwrite_is_refused_on_the_original_branch()
    {
        await RepoWithFeature();
        // On feature/x, code.txt differs from main's; a local edit to it cannot be carried to main.
        await _strict.CheckoutAsync(_repo, "feature/x");
        await _strict.CreateBranchAsync(_repo, "feature/y");
        await _strict.CheckoutAsync(_repo, "feature/y");
        await Commit("y", ("y.txt", "y\n"));
        await File.WriteAllTextAsync(P("code.txt"), "edit on y\n");
        var mainHead = await Raw("rev-parse", "main");

        await FluentActions.Awaiting(() => _lenient.MergeAsync(_repo, "feature/x", target: "main")).Should().ThrowAsync<GitCommandException>();

        (await Raw("rev-parse", "main")).Should().Be(mainHead);
        (await _strict.GetCurrentBranchAsync(_repo)).Should().Be("feature/y", "still on the branch it started on");
        (await File.ReadAllTextAsync(P("code.txt"))).Should().Be("edit on y\n");
    }

    [Fact]
    public async Task The_merge_tool_over_a_lenient_service_merges_and_keeps_the_local_change()
    {
        await RepoWithFeature();
        await File.WriteAllTextAsync(P("spec.json"), "{ \"v\": 3 }\n");
        var tool = new GitMergeTool(_lenient, _ => _repo);

        var reply = await tool.ExecuteAsync("", new() { ["branch_name"] = "feature/x", ["project_name"] = "demo" });

        reply.Should().StartWith("Merged feature/x into main");
        (await File.ReadAllTextAsync(P("spec.json"))).Should().Be("{ \"v\": 3 }\n");
    }
}
