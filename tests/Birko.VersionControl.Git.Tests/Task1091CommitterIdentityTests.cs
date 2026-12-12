using Birko.Helpers;
using FluentAssertions;
using Xunit;

namespace Birko.VersionControl.Git.Tests;

/// <summary>
/// TASK-1091 (DraCode TASK-270): GitService passed only <c>--author</c>, so git took the committer from its config, and
/// on a server user with none every commit failed with "Committer identity unknown". The committer options (falling
/// back to the author options) now go on every command that makes a commit as <c>-c user.name / user.email</c>. These
/// repositories carry a repository-level identity of their own ("Repo Config"), standing in for whatever the machine
/// has: a configured identity wins over it, which is what makes a commit work where there is none at all.
/// </summary>
public sealed class Task1091CommitterIdentityTests : IDisposable
{
    private readonly string _repo = Directory.CreateTempSubdirectory("birko_git1091_").FullName;

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_repo, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        TestTempDirectory.Delete(_repo);
    }

    private async Task<string> Raw(params string[] args)
        => (await ProcessRunner.RunAsync(new ProcessRunRequest("git", args) { WorkingDirectory = _repo })).StandardOutput.Trim();

    /// <summary>A repository not made by GitService, with its own identity and one commit.</summary>
    private async Task ForeignRepository()
    {
        await Raw("init", "-b", "main");
        await Raw("config", "user.name", "Repo Config");
        await Raw("config", "user.email", "repo@config.local");
        await File.WriteAllTextAsync(Path.Combine(_repo, "a.txt"), "a\n");
        await Raw("add", "-A");
        await Raw("commit", "-m", "base");
    }

    private async Task CommitChange(GitService git, string? authorName = null, string? authorEmail = null)
    {
        await File.AppendAllTextAsync(Path.Combine(_repo, "a.txt"), "more\n");
        await git.StageAllAsync(_repo);
        (await git.CommitAsync(_repo, "change", authorName, authorEmail)).Should().Be(CommitOutcome.Committed);
    }

    private Task<string> Head(string format) => Raw("log", "-1", $"--format={format}");

    [Fact]
    public async Task The_configured_committer_makes_the_commit_over_the_repository_identity()
    {
        await ForeignRepository();
        var git = new GitService(new GitServiceOptions
        {
            AuthorName = "Agent", AuthorEmail = "agent@app.local", CommitterName = "DraCode Server", CommitterEmail = "server@app.local",
        });

        await CommitChange(git);

        (await Head("%cn <%ce>")).Should().Be("DraCode Server <server@app.local>");
        (await Head("%an <%ae>")).Should().Be("Agent <agent@app.local>");
    }

    [Fact]
    public async Task Without_a_committer_the_author_options_are_the_committer()
    {
        await ForeignRepository();
        var git = new GitService(new GitServiceOptions { AuthorName = "Agent", AuthorEmail = "agent@app.local" });

        await CommitChange(git);

        (await Head("%cn <%ce>")).Should().Be("Agent <agent@app.local>");
    }

    [Fact]
    public async Task A_per_call_author_stays_the_author_and_the_options_commit()
    {
        await ForeignRepository();
        var git = new GitService(new GitServiceOptions { CommitterName = "DraCode Server", CommitterEmail = "server@app.local" });

        await CommitChange(git, "Jana", "jana@example.com");

        (await Head("%an <%ae>")).Should().Be("Jana <jana@example.com>");
        (await Head("%cn <%ce>")).Should().Be("DraCode Server <server@app.local>");
    }

    [Fact]
    public async Task With_no_identity_configured_git_decides_as_before()
    {
        await ForeignRepository();
        var git = new GitService(new GitServiceOptions());

        await CommitChange(git);

        (await Head("%cn <%ce>")).Should().Be("Repo Config <repo@config.local>");
    }

    [Fact]
    public async Task Half_a_committer_pair_falls_back_to_the_author_pair()
    {
        await ForeignRepository();
        var git = new GitService(new GitServiceOptions { CommitterName = "Only A Name", AuthorName = "Agent", AuthorEmail = "agent@app.local" });

        await CommitChange(git);

        (await Head("%cn <%ce>")).Should().Be("Agent <agent@app.local>");
    }

    /// <summary>
    /// DraCode's case: no identity anywhere (a server user with no git config). Runs only where the machine itself has
    /// none, a fresh container or a CI runner; a developer machine with a global identity returns early.
    /// </summary>
    [Fact]
    public async Task With_no_identity_anywhere_a_configured_identity_commits()
    {
        var machine = await ProcessRunner.RunAsync(new ProcessRunRequest("git", ["config", "--get", "user.email"]) { WorkingDirectory = _repo });
        if (machine.ExitCode == 0 && machine.StandardOutput.Trim().Length > 0) return;
        await Raw("init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "a.txt"), "a\n");
        var git = new GitService(new GitServiceOptions { CommitterName = "DraCode Server", CommitterEmail = "server@app.local" });
        await git.StageAllAsync(_repo);

        (await git.CommitAsync(_repo, "first")).Should().Be(CommitOutcome.Committed);

        (await Head("%cn <%ce>|%an <%ae>")).Should().Be("DraCode Server <server@app.local>|DraCode Server <server@app.local>");
    }

    [Fact]
    public async Task A_merge_commit_is_made_as_the_configured_identity()
    {
        await ForeignRepository();
        await Raw("checkout", "-b", "feature");
        await File.WriteAllTextAsync(Path.Combine(_repo, "b.txt"), "b\n");
        await Raw("add", "-A");
        await Raw("commit", "-m", "feature work");
        await Raw("checkout", "main");
        var git = new GitService(new GitServiceOptions { CommitterName = "DraCode Server", CommitterEmail = "server@app.local" });

        var result = await git.MergeAsync(_repo, "feature", "main");

        result.Merged.Should().BeTrue();
        (await Raw("log", "-1", "--format=%cn <%ce>|%an <%ae>", "main")).Should().Be("DraCode Server <server@app.local>|DraCode Server <server@app.local>");
    }
}
