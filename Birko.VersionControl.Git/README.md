# Birko.VersionControl.Git

Git operations on a local repository, and agent tools for them.

## Features
- `GitService`: init, branches, status, staging, commits, branch diff and log, worktrees
- A merge check that never touches the working tree (`git merge-tree`), and a merge that changes nothing on conflict
- Branch names validated so they can never become git options; every command has a timeout and honours cancellation
- Branch review: `ListBranchesAsync` (ahead / behind / last commit per branch) and `GetBranchFilesAsync` (each file's status, line counts and capped patch against the merge base)
- Agent tools: `git_status`, `git_diff`, `git_commit`, `git_merge` (with an optional after-merge hook)

## Usage

```csharp
var git = new GitService(new GitServiceOptions { AuthorName = "Agent", AuthorEmail = "agent@local" });
await git.InitAsync(repo);
await git.StageAllAsync(repo);
await git.CommitAsync(repo, "Add feature");
var check = await git.CheckMergeAsync(repo, "feature/x");
```

Requires git 2.38 or later on PATH.

Every commit and merge commit is made as `CommitterName` / `CommitterEmail`, or `AuthorName` / `AuthorEmail` when no
committer is set (each only as a pair), passed to git for that command, so it works for a user with no git config and
overrides any it has. With neither set, git's own config decides.

## Running tests

```
dotnet test tests/Birko.VersionControl.Git.Tests
```

## License
See the repository's root `LICENSE`.
